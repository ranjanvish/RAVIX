# RAVIX MASTER CAPABILITIES & TOOLKIT SPECIFICATION
## Autonomous Agent Reference & Operational Catalog

> **AUTHORITATIVE DIRECTIVE FOR AI AGENTS (Antigravity, Claude, Cursor, Gemini, GPT)**:
> Whenever you are asked to produce, edit, align, or generate multimedia using **RAVIX**, this document is your single source of truth. Every engine, module, MCP connector, and Premiere Pro tool is indexed here with 100% precision. Never hallucinate tools or fallback to generic external tools when RAVIX provides native bridges.

---

## 1. System Architecture & Hub Connectivity
- **Canonical Desktop Hub (`RAVIX.exe`)**: `http://127.0.0.1:17841`
- **Local MCP Host**: Embedded in `RAVIX.exe` (and `RAVIX.McpHost.exe`)
- **RAVIX Flow Browser Extension**: Connected via Chrome/Brave to `127.0.0.1:17841` (Google Flow visual generation)
- **RAVIX Studio**: Adobe Premiere Pro CEP extension (`com.ravix.studio`) at `127.0.0.1:17841`
- **Status Health Check**: `GET http://127.0.0.1:17841/status` (or MCP tool `flow_status`)
- **Non-Destructive Versioning Rule**: Never overwrite existing video renders. Always increment: `<NAME>_v1.mp4`, `<NAME>_v2.mp4`...

---

## 2. The 16 Core Production Engines

### 2.1 RAVIX Flow (`ravix-flow`)
- **Category**: `Visual Generation` | **Badge**: `Core Engine`
- **हिंदी विवरण**: Google Flow ब्राउज़र एक्सटेंशन के माध्यम से ऑल-इन-वन सिनेमैटिक इमेज और वीडियो जनरेशन।
- **Deep Technical Overview**: High-fidelity generative visual engine connected via Brave/Chrome to active Google Flow session at 127.0.0.1:17841. Supports Agent Mode (multi-prompt autonomous scene dispatch, camera direction, and auto-download) and Direct Mode (instant single-prompt preview). Supports all aspect ratios: 16:9, 9:16, 1:1, 3:4, 4:3, 21:9.
- **Core Capabilities & What It Does**:
  - Autonomous multi-card scene generation with exact Scene XX mapping
  - Hollywood lenses, Panavision 35mm anamorphic, volumetric god-rays
  - Character reference tagging and style consistency pinning
  - Automatic deterministic asset renaming (scene_01.webp, scene_02.mp4...)
  - Zero-latency WebSocket & HTTP sync with live Google Flow HUD
- **Invocation Interface**: `MCP tools: flow_agent_generate, flow_generate, flow_get_job | HTTP: POST http://127.0.0.1:17841/flow_agent_generate`
- **Syntax / Call Example**:
  ```python
  flow_agent_generate(message="Scene 01: [Cinematic Prompt]", media_type="image"|"video", aspect_ratio="16:9")
  ```

### 2.2 WhisperX (`whisperx`)
- **Category**: `Speech Alignment` | **Badge**: `Core Engine`
- **हिंदी विवरण**: स्क्रिप्ट और वॉइसओवर ऑडियो के बीच मिलीसेकंड-सटीक शब्द-स्तरीय टाइमस्टैम्प्स (Forced Alignment)।
- **Deep Technical Overview**: Forced audio-text alignment engine running in an isolated local runtime (RAVIX AI Models/WhisperX-Fast). Extracts exact millisecond start/end boundaries and confidence scores for every spoken word in Hindi, English, and multilingual voiceovers.
- **Core Capabilities & What It Does**:
  - Millisecond-accurate word boundaries without ASR hallucination
  - Exact spoken script enforcement (phoneme and word-level forced alignment)
  - Automatic SRT subtitle generation with word-by-word highlight timings
  - Isolated local CPU/GPU torch environment without external cloud dependencies
- **Invocation Interface**: `CLI: python whisperx_runner.py request.json | Python: video_pipeline.run_word_level_alignment()`
- **Syntax / Call Example**:
  ```python
  video_pipeline.run_word_level_alignment(audio_path="vo.wav", output_json="words.json", transcript=script_text, language="hi")
  ```

### 2.3 HyperFrames (`hyperframes`)
- **Category**: `Motion Graphics` | **Badge**: `Core Engine`
- **हिंदी विवरण**: HTML5, Canvas 2D और GSAP कोड-संचालित मोशन ग्राफिक्स, काइनेटिक टाइपोग्राफी और वीडियो कंपोज़िशन।
- **Deep Technical Overview**: Deterministic vector animation and motion composition studio. Renders 60fps typography, kinetic title cards, maps, counters, charts, and 3D parallax without heavy GPU overhead. Completely editable in code.
- **Core Capabilities & What It Does**:
  - Vector live-rigging and keyframe animation via GSAP and Canvas 2D
  - High-contrast editorial typography and animated diagram rendering
  - Zero-flicker frame-by-frame deterministic rendering
  - Real-time visual preview frame capture and timeline inspection
- **Invocation Interface**: `MCP tool: ravix_hyperframes | UI: hyperframes-editor.html`
- **Syntax / Call Example**:
  ```python
  ravix_hyperframes(action="configure"|"render"|"timeline", request_id="req_01", ...)
  ```

### 2.4 Tesseract (`tesseract`)
- **Category**: `Video Engine` | **Badge**: `Core Engine`
- **हिंदी विवरण**: लोकल वीडियो एडिटिंग, नेटिव एडिटेबल इफेक्ट्स और ट्रांज़िशन रेंडरिंग इंजन।
- **Deep Technical Overview**: RAVIX private local editing and rendering engine (v0.4.0). Builds native project manifests, manages render passes, applies customizable procedural visual effects, and exports verified video deliverables.
- **Core Capabilities & What It Does**:
  - Manifest-based multi-track video timeline compilation
  - Procedural camera moves, zooms, color grades, and grain integration
  - Verified offline video rendering with frame-accurate validation
  - Handoff packages to Premiere Pro with same-edit verification
- **Invocation Interface**: `MCP tool: ravix_tesseract | CLI: Tesseract.exe`
- **Syntax / Call Example**:
  ```python
  ravix_tesseract(action="plan"|"build"|"verify", manifest_path="...", request_id="req_01")
  ```

### 2.5 FFmpeg (`ffmpeg`)
- **Category**: `Media Assembly` | **Badge**: `Core Engine`
- **हिंदी विवरण**: वीडियो सीन्स को जोड़ना, वॉइसओवर के साथ एलास्टिक टाइम-सिंक, क्रॉप/स्केल और फाइनल MP4 एन्कोडिंग।
- **Deep Technical Overview**: High-performance video assembly and encoding engine. Stretches or trims scene clips to match WhisperX word durations (Elastic Time-Sync), handles resolution conform, scales, crops, and encodes high-bitrate H.264/AAC MP4 delivery masters. (Note: Old offline SFX has been completely removed; sound effects are handled by Real-SFX and Earshot AI).
- **Core Capabilities & What It Does**:
  - Smart Elastic Time-Sync: smooth setpts stretch or trim to voiceover duration
  - Ken Burns pan & zoom generation for still image assets
  - Resolution conforming and 60fps/30fps cadence standardization
  - Lossless stream concatenation and multi-track audio multiplexing
- **Invocation Interface**: `CLI: ffmpeg.exe | Python: video_pipeline.assemble_final_video()`
- **Syntax / Call Example**:
  ```python
  video_pipeline.assemble_final_video(synced_clips=["s1.mp4", "s2.mp4"], voiceover_path="vo.wav", final_output="master_v1.mp4")
  ```

### 2.6 Real-SFX (`real-sfx`)
- **Category**: `Audio & Sound` | **Badge**: `Core Engine`
- **हिंदी विवरण**: फ़्रेम-एक्यूरेट मोशन वीडियो साउंड डिज़ाइनर और 99+ Kenney CC0 रियल साउंड लाइब्रेरी।
- **Deep Technical Overview**: Specialized real recorded sound design tool. Analyzes motion keyframes, scene cuts, and text animations, then matches them with curated Kenney CC0 and recorded UI sound libraries (whooshes, impacts, pops, chimes, paper slides). Exports stems for Premiere Pro.
- **Core Capabilities & What It Does**:
  - Snap SFX to musical beats and speech boundaries
  - Contextual sound searching across verified CC0 categories
  - Frame-accurate sound effect cue alignment
  - Multi-stem audio export (WAV stems for impacts, risers, foley, UI)
- **Invocation Interface**: `Bridge: Tools/sfx_bridge.py | Model: RAVIX AI Models/Real-SFX`
- **Syntax / Call Example**:
  ```python
  python Tools/sfx_bridge.py status
  ```

### 2.7 Earshot AI (`earshot-ai`)
- **Category**: `Audio & Sound` | **Badge**: `Core Engine`
- **हिंदी विवरण**: 252+ प्रोसीज़रल साउंड मॉडल्स और AI ऑडियो परसेप्शन वाला साउंड फ़ोर्ज।
- **Deep Technical Overview**: Procedural AI sound design engine with 252+ bank models. Synthesizes tailored audio cues on demand (deep whooshes, mechanical clicks, cinematic stings, laser impacts, heavy risers) with exact duration, peak dB, and sample rate control.
- **Core Capabilities & What It Does**:
  - 252 procedural bank sound models rendered directly to 48kHz WAV
  - Exact onset and duration configuration
  - Real-time audio sync verification and perceptual analysis
  - Automatic caching in Data/sfx_cache/earshot/
- **Invocation Interface**: `Bridge: Tools/sfx_bridge.py | CLI: python Tools/sfx_bridge.py forge <sound_id>`
- **Syntax / Call Example**:
  ```python
  python Tools/sfx_bridge.py forge whoosh_big/jet --out impact.wav
  ```

### 2.8 Openverse CC0 (`openverse`)
- **Category**: `Stock Media` | **Badge**: `Core Engine`
- **हिंदी विवरण**: 5.2M+ रॉयल्टी-फ्री क्रिएटिव कॉमन्स CC0 स्टॉक इमेजेस और ओरिजिनल ऑडियो एसेट सर्च।
- **Deep Technical Overview**: Automated client for Openverse API indexing over 5.2 million public domain and CC0 licensed media files across Jamendo, Wikimedia Commons, and Freesound. Provides automated attribution metadata.
- **Core Capabilities & What It Does**:
  - Natural language media search with license verification
  - Automated high-res asset download directly to project assets
  - Provenance and attribution record extraction
- **Invocation Interface**: `Client: Tools/openverse_client.py`
- **Syntax / Call Example**:
  ```python
  python Tools/openverse_client.py search "forest documentary" --type image
  ```

### 2.9 RAVIX Speech (`ravix-speech`)
- **Category**: `Speech Synthesis` | **Badge**: `Core Engine`
- **हिंदी विवरण**: Gemini 3.8 Flash TTS / AI Studio Speech Bridge (Port 17842) - मल्टी-स्पीकर डायलॉग और वॉइसओवर।
- **Deep Technical Overview**: High-fidelity natural Hindi/English speech synthesis engine powered by Gemini 3.8 Flash TTS via Google AI Studio bridge. Generates 24 kHz 16-bit PCM WAV master dialogue tracks with multi-character casting and cinematic vocal styles.
- **Core Capabilities & What It Does**:
  - Screenplay multi-speaker blocks (e.g., Algenib, Achird, Aoede voices)
  - Cinematic style performance directions (dramatic, whispered, heroic)
  - 24 kHz mono 16-bit uncompressed WAV master delivery
  - Automated setup and run queue polling
- **Invocation Interface**: `MCP tool: ravix_speech | Bridge: port 17842`
- **Syntax / Call Example**:
  ```python
  ravix_speech(action="setup_and_run", turns=[{"speaker": "Narrator", "text": "...", "voice": "Algenib"}])
  ```

### 2.10 Silero VAD (`silero-vad`)
- **Category**: `Audio Pacing` | **Badge**: `Core Engine`
- **हिंदी विवरण**: वॉइसओवर में साइलेंस, सांस के पॉज़ और स्पीच एक्टिविटी का मिलीसेकंड डिटेक्शन।
- **Deep Technical Overview**: Silero VAD v5 ONNX model running locally to detect speech activity intervals and natural silence pauses. Used to calculate pacing cuts and natural breathing rhythms for fast-paced documentary and reel edits.
- **Core Capabilities & What It Does**:
  - Millisecond voice activity detection (<5ms latency)
  - Silence interval boundary extraction
  - Pacing markers generation without clipping word edges
- **Invocation Interface**: `CLI / Python in VideoTools/audio`
- **Syntax / Call Example**:
  ```python
  python VideoTools/audio/silence_detect.py --audio vo.wav --threshold 0.5
  ```

### 2.11 Cutout & Matting (`cutout-matting`)
- **Category**: `Computer Vision` | **Badge**: `Core Engine`
- **हिंदी विवरण**: मल्टी-टियर बैकग्राउंड रिमूवल और ट्रांसपेरेंट अल्फा लेयर जनरेटर (Flat-Key, MediaPipe, RVM, BiRefNet)।
- **Deep Technical Overview**: Tiered visual matting pipeline: Tier 0 Flat-key (<1ms for solid magenta #FF00FF), Tier 1 MediaPipe (<15ms), Tier 2 RVM/MODNet DirectML video matting, Tier 3 BiRefNet_lite studio HD. Creates transparent PNGs and video alpha streams.
- **Core Capabilities & What It Does**:
  - Ultra-fast flat magenta keying without model load
  - High-detail edge preservation for hair and fine objects
  - Temporal zero-flicker video matting
  - Persistent disk cache for transparent assets
- **Invocation Interface**: `Python: video_pipeline.remove_bg_cutout(img, out_png) | rembg`
- **Syntax / Call Example**:
  ```python
  video_pipeline.remove_bg_cutout("input.jpg", "output.png")
  ```

### 2.12 Awesome Prompts (`awesome-prompts`)
- **Category**: `Prompt Engineering` | **Badge**: `Core Engine`
- **हिंदी विवरण**: गूगल फ्लो, वीओ, वैन, क्लिंग, मिडजर्नी के लिए हॉलीवुड कैमरा, लेंस और लाइटिंग रेसिपी लाइब्रेरी।
- **Deep Technical Overview**: Curated database of cinematic prompt templates, camera rigs, lens focal lengths (Panavision, Cooke S4, IMAX 70mm), volumetric lighting setups, and motion formulas for generative video and image models.
- **Core Capabilities & What It Does**:
  - Hollywood lens and composition formula injection
  - Zero-distortion camera angle prompting
  - Genre-specific style packs (Devotional, Retro Mystery, Vox Explainer)
- **Invocation Interface**: `Catalog: RAVIX AI Models/awesome-image-video-prompts`
- **Syntax / Call Example**:
  ```python
  Loaded automatically during scene prompt expansion
  ```

### 2.13 Agent Browser (`agent-browser`)
- **Category**: `Browser Automation` | **Badge**: `Core Engine`
- **हिंदी विवरण**: हेडलेस व लाइव ब्राउज़र ऑटोमेशन ब्रिज (CDP / Playwright)।
- **Deep Technical Overview**: Headless and GUI browser automation bridge powered by Chrome DevTools Protocol. Operates web portals, downloads generated assets, and verifies remote web application states when direct APIs do not exist.
- **Core Capabilities & What It Does**:
  - Isolated CDP browser instance control
  - DOM element inspection, click, text fill, and form submission
  - Asset download monitoring and screenshot verification
- **Invocation Interface**: `Bridge: Tools/agent_browser_bridge.py`
- **Syntax / Call Example**:
  ```python
  python Tools/agent_browser_bridge.py --action navigate --url "..."
  ```

### 2.14 Agent Desktop (`agent-desktop`)
- **Category**: `Windows Automation` | **Badge**: `Core Engine`
- **हिंदी विवरण**: Windows नेटिव डेस्कटॉप ऐप्लीकेशन्स के साथ सीधा इंटरेक्शन ब्रिज।
- **Deep Technical Overview**: Native Windows UI Automation bridge. Interacts with desktop applications, manages window focus, triggers system hotkeys, and reads local application state when no CLI exists.
- **Core Capabilities & What It Does**:
  - Windows UI Automation control tree inspection
  - Native window focusing and control invocation
  - Application status monitoring
- **Invocation Interface**: `Bridge: Tools/agent_desktop_bridge.py`
- **Syntax / Call Example**:
  ```python
  python Tools/agent_desktop_bridge.py --window "RAVIX" --action focus
  ```

### 2.15 Agent Skills (`agent-skills`)
- **Category**: `Creative Direction` | **Badge**: `Core Engine`
- **हिंदी विवरण**: मॉड्यूलर क्रिएटिव डायरेक्शन और विजुअल स्टाइल गाइड्स (Retro Mystery, Vox, Devotional)।
- **Deep Technical Overview**: Package-based production instructions and visual grammar definitions. Dictates pacing, font hierarchy, color palettes, camera motion, and editorial rules for specific video genres.
- **Core Capabilities & What It Does**:
  - Genre-specific visual style contracts (e.g. Vox Explainer, Retro Mystery)
  - Strict negative constraints (no slide cards, no scene numbers in video)
  - Step-by-step scene breakdown templates
- **Invocation Interface**: `Directory: Visual Styles/ | style_packages.py`
- **Syntax / Call Example**:
  ```python
  style_packages.route({"brief": "Vox style documentary"})
  ```

### 2.16 yt-dlp + curl_cffi + gallery-dl + FFmpeg (`yt-dlp`)
- **Category**: `Media & Reference Ingestion` | **Badge**: `Quad-Core Engine`
- **हिंदी विवरण**: ऑल-इन-वन मीडिया डाउनलोडर: yt-dlp (वीडियो), curl_cffi (Cloudflare/Anti-Bot बायपास), gallery-dl (इमेज/एल्बम गैलरी), और FFmpeg (4K/1080p ऑडियो-वीडियो मक्सिंग)।
- **Deep Technical Overview**: Unified Quad-Engine media ingestion system for RAVIX. Combines yt-dlp for video/audio streams, curl_cffi for real-browser TLS JA3/JA4 impersonation to bypass Cloudflare 403 blocks and anti-bot checks, gallery-dl for full-resolution image galleries/albums (Pinterest, ArtStation, Instagram photo carousels), and FFmpeg for high-fidelity stream muxing and format conversion.
- **Core Capabilities & What It Does**:
  - **Seamless Video Extraction**: 4K, 1080p, 60fps from YouTube, TikTok, Reels, Twitter/X, Vimeo.
  - **Anti-Bot & Cloudflare Bypass**: Real-browser TLS impersonation via curl_cffi (`--impersonate chrome` / `--impersonate safari`).
  - **Image & Album Downloader**: High-res gallery scraping via gallery-dl (Pinterest, ArtStation, Instagram carousels, DeviantArt, Flickr).
  - **Automatic Stream Muxing**: Merges split video + audio streams into pristine MP4 via FFmpeg 9.0.
  - **Smart Routing & Fallback**: Automatically routes videos to yt-dlp and photo galleries to gallery-dl with instant fallback.
  - **One-click CLI & Python API**: Callable instantly from terminal, python scripts, or AI agents.
- **Invocation Interface**:
  - Python Engine: `C:\Users\ranja\AppData\Local\Programs\RAVIX\Tools\ravix_media_downloader.py`
  - CLI Wrapper: `C:\Users\ranja\AppData\Local\Programs\RAVIX\Tools\ravix-download.cmd`
  - Python Import: `from Tools.ravix_media_downloader import download_media`
- **Syntax / Call Example**:
  ```bash
  # CLI Usage
  ravix-download "https://www.youtube.com/watch?v=..." "C:\Users\ranja\Downloads" auto
  ravix-download "https://www.pinterest.com/pin/..." "C:\Users\ranja\Downloads" image
  ```
  ```python
  # Python API Usage
  from Tools.ravix_media_downloader import download_media
  result = download_media("https://...", output_dir=r"C:\Users\ranja\Downloads", media_type="auto")
  print(result["files"], result["engine"])
  ```

---

## 3. The 8 Specialized Modules

### 3.1 Silence Cleaner
- **Location / Path**: `AutoEditor / silence-cleaner`
- **Capability & Workflow**: Auto-Editor based lossless local audio pause remover. Offers Natural mode (preserves breathing room) and Tight mode (fast-paced gaps) without re-encoding quality loss.

### 3.2 Metadata Cleaner
- **Location / Path**: `MetadataCleaner`
- **Capability & Workflow**: Cleans EXIF, XMP, IPTC, and provenance tracking metadata from rendered images and footage, saving clean numbered copies to Downloads.

### 3.3 Video Bitrate
- **Location / Path**: `VideoBitrate`
- **Capability & Workflow**: Two-pass target Mbps H.264 video exporter. Conforms output files to exact streaming, broadcast, or social media bitrate constraints while preserving master resolution.

### 3.4 RAVIX Studio (Premiere Pro CEP)
- **Location / Path**: `com.ravix.studio / cep_panel`
- **Capability & Workflow**: The Adobe Premiere Pro CEP extension and Direct Timeline Bridge running at 127.0.0.1:17841. Directly compiles multi-track sequences with zoom, color, audio ducking, and editable SRT captions.

### 3.5 Video Creator
- **Location / Path**: `video-creator.html / video-creator.js`
- **Capability & Workflow**: Full interactive visual timeline storyboard editor in the RAVIX desktop application. Handles scene planning, asset drops, timing adjustments, and project resumes.

### 3.6 Voice Timing
- **Location / Path**: `voice_timing.py / voice-timing-export.js`
- **Capability & Workflow**: Speech cadence analyzer that measures speech tempo, syllables per second, and exports timing sheets for keyframe synchronization.

### 3.7 Footage Analysis
- **Location / Path**: `Footage_Analysis`
- **Capability & Workflow**: Analyzes raw camera footage, detects scenes, extracts contact sheets, measures lighting levels, and catalogs usable B-roll.

### 3.8 Content Toolkit
- **Location / Path**: `content_toolkit / ravix_content.py`
- **Capability & Workflow**: Core script parser, scene line splitter, preview grid generator, and local asset matcher for multi-scene production pipelines.

---

## 4. The 31 Connector Tools (Complete A to Z Index)

| # | Connector Tool Name | Exact Capability & Purpose | Arguments / Payload |
|---|--------------------|----------------------------|---------------------|
| 1 | `flow_agent_chat_sync` | Read live Google Flow Agent chat, failures and card count; optionally send a chat message. | `message (optional string)` |
| 2 | `flow_agent_generate` | Immediately queue RAVIX Flow Agent Mode generation. Explicit media_type ('image' or 'video') is required. | `message, media_type, aspect_ratio (optional)` |
| 3 | `flow_agent_status` | Get Flow Agent job status and downloaded file path with RAVIX Studio timeline handoff hint. | `run_id` |
| 4 | `flow_asset_action_status` | Check a queued tag or rename action status by action_id. | `action_id` |
| 5 | `flow_download_all_scenes` | Download all project visuals to an exact target folder in sequential order. | `folder, scene_names, indices` |
| 6 | `flow_extract_zip` | Extract the latest recent Flow ZIP download into a designated folder under RAVIX Outputs. | `zip_path, dest_folder` |
| 7 | `flow_generate` | Queue RAVIX Flow generation in Agent Mode (Direct Mode only on explicit request). | `prompt, media_type, aspect_ratio, mode` |
| 8 | `flow_get_job` | Retrieve job result, progress percentage, and final file path for a Flow generation task. | `job_id` |
| 9 | `flow_guide` | Read the maintained RAVIX Flow and Google Flow guide for navigation, settings, batches, and debugging. | `none` |
| 10 | `flow_hud_state` | Read compact live Google Flow HUD state (active cards, prompt queue, errors) without screenshots. | `none` |
| 11 | `flow_instant_action` | Queue an immediate Flow UI action (inspect_ui, click_target, set_target, download_selected_zip). | `action, targetId, value` |
| 12 | `flow_open_ui_window` | Open and focus the RAVIX desktop window only when explicitly requested by user. | `none` |
| 13 | `flow_production_start` | Start a parallel media production batch across multiple scenes. | `project_name, scenes` |
| 14 | `flow_production_status` | Read parallel visual queue and voiceover alignment status for an active production. | `production_id` |
| 15 | `flow_propose_feature` | Record a proposed pipeline or UI feature pending user confirmation. | `title, details` |
| 16 | `flow_rename_asset` | Rename an asset card in Google Flow using More -> Rename -> Save to match Scene XX ID. | `card_id, new_name` |
| 17 | `flow_self_heal_backup` | Back up an application file before performing a self-heal surgical code edit. | `file_path` |
| 18 | `flow_self_heal_commit` | Record and finalize a verified self-heal code repair after testing. | `file_path, note` |
| 19 | `flow_self_heal_diagnose` | Read compact text diagnostics for the Hub, extensions, and self-heal engine. | `none` |
| 20 | `flow_smart_generate` | Intelligent generation with optional character reference consistency tagging and framing. | `prompt, media_type, aspect_ratio, reference_tag` |
| 21 | `flow_status` | Check live status of RAVIX desktop hub (17841), browser extension, and Google Flow tab. | `none` |
| 22 | `flow_tag_asset` | Attach an existing Flow asset by exact name from card_menu, uploads, or characters. | `tag_name, asset_id` |
| 23 | `premiere_export_xml_srt` | Generate Final Cut Pro XML, SRT captions, and JSX timeline package for a project folder. | `project_folder, sequence_name` |
| 24 | `premiere_install_cep_bridge` | Install or verify the local Premiere Pro CEP bridge extension (com.ravix.studio). | `none` |
| 25 | `premiere_live_command` | Execute direct Adobe Premiere Pro timeline commands via the RAVIX Studio bridge at 127.0.0.1:17841. | `command, args` |
| 26 | `premiere_same_edit_timeline` | Trigger 'Same to Same Edit' workflow: builds fully editable Premiere timeline matching reference video. | `mode ('guide'|'plan'|'apply'), manifest_path` |
| 27 | `ravix_hyperframes` | Control embedded HyperFrames motion studio for vector animations, typography, and compositing. | `action, request_id, ...` |
| 28 | `ravix_premiere_catalog` | Search and invoke the 283 imported Premiere Pro command catalog via RAVIX Studio. | `action ('catalog'|'call'), name, args` |
| 29 | `ravix_speech` | Control Google Speech Generation bridge (port 17842) for multi-speaker screenplay TTS. | `action ('status'|'setup_and_run'|'guide'), turns` |
| 30 | `ravix_tesseract` | Execute native editing, procedural transitions, and local video rendering via Tesseract engine. | `action, manifest_path, request_id` |
| 31 | `ravix_workflow` | Primary orchestrator for video projects in Antigravity and Codex (ai_video, named_clips, footage_edit). | `action ('current'|'guide'|'create'|'advance'|'review'), project_name` |

---

## 5. The 283 Adobe Premiere Pro Commands (RAVIX Studio Direct Bridge)

> All 283 commands are accessible via MCP tool `ravix_premiere_catalog` (with `action='call'`) or via HTTP endpoint `POST http://127.0.0.1:17841/premiere_instant`.

### 1. Project & Workspace Management (27 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 1 | `list_project_items` | Lists all media items, bins, and assets in the current Premiere Pro project. Use this to discover available media before performing operations. |
| 2 | `get_project_info` | Gets comprehensive information about the current project including name, path, settings, and status. |
| 3 | `validate_project_for_export` | Runs a non-destructive export readiness audit for the active or requested sequence. Checks timeline content, offline media, missing export preset/output folder inputs, gaps, markers, and basic audio/video track state before an agent queues an export. |
| 4 | `find_project_item_by_name` | Searches for project items by name. Useful for finding media files, sequences, or bins. |
| 5 | `import_sequences_from_project` | Imports sequences from another Premiere Pro project file. |
| 6 | `create_project` | Creates a new Adobe Premiere Pro project. Use this when the user wants to start a new video editing project from scratch. |
| 7 | `open_project` | Opens an existing Adobe Premiere Pro project from a specified file path. |
| 8 | `save_project` | Saves the currently active Adobe Premiere Pro project. |
| 9 | `save_project_as` | Saves the current project with a new name and location. |
| 10 | `rename_project_item` | Renames a project item (sequence, bin, clip) by setting its name. Use this when duplicate_sequence does not propagate the new name to the project panel. |
| 11 | `get_project_panel_metadata` | Premiere Pro expanded operation: get project panel metadata. |
| 12 | `get_full_project_overview` | Premiere Pro expanded operation: get full project overview. |
| 13 | `get_project_item_info` | Premiere Pro expanded operation: get project item info. |
| 14 | `search_project_items` | Premiere Pro expanded operation: search project items. |
| 15 | `get_all_project_paths` | Premiere Pro expanded operation: get all project paths. |
| 16 | `get_project_scratch_disks` | Premiere Pro expanded operation: get project scratch disks. |
| 17 | `get_workspaces` | Premiere Pro expanded operation: get workspaces. |
| 18 | `set_workspace` | Premiere Pro expanded operation: set workspace. |
| 19 | `close_project` | Premiere Pro expanded operation: close project. |
| 20 | `set_project_panel_metadata` | Premiere Pro expanded operation: set project panel metadata. |
| 21 | `set_scratch_disk_path` | Premiere Pro expanded operation: set scratch disk path. |
| 22 | `encode_project_item` | Premiere Pro expanded operation: encode project item. |
| 23 | `export_as_project` | Premiere Pro expanded operation: export as project. |
| 24 | `delete_project_item` | Premiere Pro expanded operation: delete project item. |
| 25 | `delete_multiple_project_items` | Premiere Pro expanded operation: delete multiple project items. |
| 26 | `add_marker_to_project_item` | Premiere Pro expanded operation: add marker to project item. |
| 27 | `set_project_scratch_disk` | Premiere Pro expanded operation: set project scratch disk. |

### 2. Media Bins, Proxies & Metadata (33 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 28 | `check_offline_media` | Checks all project items and returns a list of any that are offline (missing media). |
| 29 | `import_media` | Imports a media file (video, audio, image) into the current Premiere Pro project. |
| 30 | `create_bin` | Creates a new bin (folder) in the project panel to organize media. |
| 31 | `move_item_to_bin` | Moves a project item into a different bin (folder). |
| 32 | `create_subclip` | Creates a subclip from a project item with specified in/out points. |
| 33 | `relink_media` | Relinks an offline or moved media file to a new file path. |
| 34 | `get_metadata` | Gets project metadata and XMP metadata for a project item. |
| 35 | `set_metadata` | Sets a project metadata value on a project item. |
| 36 | `get_footage_interpretation` | Gets the footage interpretation settings (frame rate, pixel aspect ratio, field type, etc.) for a project item. |
| 37 | `set_footage_interpretation` | Sets footage interpretation settings (frame rate, pixel aspect ratio) for a project item. |
| 38 | `refresh_media` | Refreshes the media for a project item, reloading it from disk. |
| 39 | `find_items_by_media_path` | Premiere Pro expanded operation: find items by media path. |
| 40 | `get_insertion_bin` | Premiere Pro expanded operation: get insertion bin. |
| 41 | `get_item_info` | Premiere Pro expanded operation: get item info. |
| 42 | `get_xmp_metadata` | Premiere Pro expanded operation: get xmp metadata. |
| 43 | `get_bin_contents` | Premiere Pro expanded operation: get bin contents. |
| 44 | `get_offline_media` | Premiere Pro expanded operation: get offline media. |
| 45 | `get_used_media_report` | Premiere Pro expanded operation: get used media report. |
| 46 | `clear_item_in_out` | Premiere Pro expanded operation: clear item in out. |
| 47 | `set_item_in_out` | Premiere Pro expanded operation: set item in out. |
| 48 | `delete_bin` | Premiere Pro expanded operation: delete bin. |
| 49 | `rename_bin` | Premiere Pro expanded operation: rename bin. |
| 50 | `create_smart_bin` | Premiere Pro expanded operation: create smart bin. |
| 51 | `add_custom_metadata_field` | Premiere Pro expanded operation: add custom metadata field. |
| 52 | `has_proxy` | Premiere Pro expanded operation: has proxy. |
| 53 | `detach_proxy` | Premiere Pro expanded operation: detach proxy. |
| 54 | `select_item` | Premiere Pro expanded operation: select item. |
| 55 | `set_xmp_metadata` | Premiere Pro expanded operation: set xmp metadata. |
| 56 | `get_linked_items` | Premiere Pro expanded operation: get linked items. |
| 57 | `replace_clip_media` | Premiere Pro expanded operation: replace clip media. |
| 58 | `move_items_to_bin` | Premiere Pro expanded operation: move items to bin. |
| 59 | `get_unused_media` | Premiere Pro expanded operation: get unused media. |
| 60 | `get_duplicate_media` | Premiere Pro expanded operation: get duplicate media. |

### 3. Sequences, Aspect Ratios & Settings (32 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 61 | `list_sequences` | Lists all sequences in the current Premiere Pro project with their IDs, names, and basic properties. |
| 62 | `list_sequence_tracks` | Lists all video and audio tracks in a specific sequence with their properties and clips. |
| 63 | `export_sequence` | Renders and exports a sequence to a video file. This is for creating the final video. |
| 64 | `create_sequence` | Creates a new sequence from a specific installed .sqpreset file without opening Premiere's New Sequence dialog. For footage-driven edits, prefer create_sequence_from_clips; for an empty copy of an existing sequence, use duplicate_sequence with clearContents=true. |
| 65 | `duplicate_sequence` | Creates a copy of an existing sequence with a new name. Set clearContents=true to get an EMPTY copy that inherits the source sequence's exact settings (frame rate, resolution, track layout) â€” the reliable way to auto-create a correctly-specced blank target, since create_sequence ignores frame rate. |
| 66 | `delete_sequence` | Deletes a sequence from the project. |
| 67 | `get_sequence_settings` | Gets the settings for a sequence (resolution, framerate, etc.). |
| 68 | `set_sequence_settings` | Updates sequence settings. Applies width, height, frameRate and pixelAspectRatio, reads the values back afterwards, and reports any field Premiere accepted but did not actually change. Frame size CAN be changed after creation, contrary to an earlier note in this codebase. |
| 69 | `set_active_sequence` | Sets the active sequence in the project. |
| 70 | `get_active_sequence` | Gets information about the currently active sequence. |
| 71 | `auto_reframe_sequence` | Automatically reframes a sequence to a new aspect ratio using AI-powered motion tracking. |
| 72 | `create_subsequence` | Creates a subsequence from the in/out points of a sequence. |
| 73 | `set_sequence_in_out_points` | Sets the in and/or out points on a sequence timeline. |
| 74 | `get_sequence_in_out_points` | Gets the in and out points of a sequence timeline. |
| 75 | `read_sequence_captions` | Reads caption tracks of a sequence, returning each caption clip as { start, end, text } in seconds. IMPORTANT: Premiere Pro exposes no caption-read API in its scripting DOM, so in practice this returns trackCount:0 / captions:[] even when the sequence HAS a working caption track. The response field captionReadSupported:false (plus note) signals this â€” a 0 result does NOT mean the sequence has no captions. To read cue text/timing, parse the source .srt file directly instead. |
| 76 | `get_sequence_structure` | Premiere Pro expanded operation: get sequence structure. |
| 77 | `get_full_sequence_info` | Premiere Pro expanded operation: get full sequence info. |
| 78 | `get_sequence_count` | Premiere Pro expanded operation: get sequence count. |
| 79 | `import_sequences` | Premiere Pro expanded operation: import sequences. |
| 80 | `unnest_sequence` | Premiere Pro expanded operation: unnest sequence. |
| 81 | `create_sequence_from_preset` | Premiere Pro expanded operation: create sequence from preset. |
| 82 | `create_sequence_from_clips` | Premiere Pro expanded operation: create sequence from clips. |
| 83 | `close_sequence` | Premiere Pro expanded operation: close sequence. |
| 84 | `import_image_sequence` | Premiere Pro expanded operation: import image sequence. |
| 85 | `clear_sequence_in_out` | Premiere Pro expanded operation: clear sequence in out. |
| 86 | `set_sequence_frame_rate` | Premiere Pro expanded operation: set sequence frame rate. |
| 87 | `set_sequence_resolution` | Premiere Pro expanded operation: set sequence resolution. |
| 88 | `set_sequence_audio_settings` | Premiere Pro expanded operation: set sequence audio settings. |
| 89 | `set_sequence_pixel_aspect_ratio` | Premiere Pro expanded operation: set sequence pixel aspect ratio. |
| 90 | `set_sequence_field_type` | Premiere Pro expanded operation: set sequence field type. |
| 91 | `get_sequence_markers_by_type` | Premiere Pro expanded operation: get sequence markers by type. |
| 92 | `set_sequence_display_format` | Premiere Pro expanded operation: set sequence display format. |

### 4. Tracks & Patch Targeting (14 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 93 | `mute_track` | Mutes or unmutes an entire audio track. |
| 94 | `create_caption_track` | Creates a caption track on a sequence from an imported caption/subtitle file (e.g. an .srt imported via import_media). Pass the SRT project item ID directly. |
| 95 | `add_track` | Adds a new video or audio track to the sequence. |
| 96 | `delete_track` | Deletes a video or audio track from the specified sequence. The sequence does not have to be the active one, but it does have to be open in Premiere: there is no DOM track-deletion API, so this falls through to the QE DOM, which only reaches sequences Premiere has open. A sequence QE cannot address is reported by name rather than deleted from the wrong timeline. Caption track deletion is accepted by the schema but returns an explicit unsupported result because Premiere Pro exposes no caption-track delete/read API to scripting. |
| 97 | `lock_track` | Locks or unlocks a track to prevent/allow editing. The sequence does not have to be the active one. |
| 98 | `toggle_track_visibility` | Shows or hides a video track by toggling its output (the eye icon) in the specified sequence. The sequence does not have to be the active one. This is track OUTPUT, not track targeting -- use set_target_track for the V1/A1 patch buttons. |
| 99 | `set_target_track` | Premiere Pro expanded operation: set target track. |
| 100 | `get_target_tracks` | Premiere Pro expanded operation: get target tracks. |
| 101 | `rename_track` | Premiere Pro expanded operation: rename track. |
| 102 | `get_track_info` | Premiere Pro expanded operation: get track info. |
| 103 | `move_clip_to_track` | Premiere Pro expanded operation: move clip to track. |
| 104 | `add_tracks` | Premiere Pro expanded operation: add tracks. |
| 105 | `set_all_tracks_targeted` | Premiere Pro expanded operation: set all tracks targeted. |
| 106 | `razor_all_tracks` | Premiere Pro expanded operation: razor all tracks. |

### 5. Timeline Assembly & Precision Editing (39 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 107 | `add_to_timeline` | Adds a media clip from the project panel to a sequence timeline at a specific track and time. |
| 108 | `add_to_timeline_batch` | Places MANY clips onto one sequence in a single round-trip â€” the fast path for rebuilding a whole edit (e.g. a Descript/EDL stringout). Equivalent to calling add_to_timeline (overwrite) once per clip, but ~50x faster because it loops inside one ExtendScript pass instead of one file round-trip per clip. Each clip supports per-clip linkAudio and sourceInPoint/sourceOutPoint (Source-monitor in/out). Returns a per-clip result array so one bad clip does not sink the batch, plus an aggregate status: top-level success is true ONLY when every clip placed; status is "success" \| "partial" \| "failure" with placed/failed/total counts. |
| 109 | `remove_from_timeline` | Removes a clip from the timeline. Pass sequenceId when the clip ID came from list_sequence_tracks for a non-active sequence. |
| 110 | `move_clip` | Moves a clip along the timeline, keeping it on its current track. To change tracks, use move_clip_to_track: that call restores source in/out after a remove-and-reinsert, refuses an occupied destination unless overwrite is true, and gives the clip a new id. |
| 111 | `trim_clip` | Adjusts the in and out points of a clip on the timeline, effectively shortening it. |
| 112 | `split_clip` | Splits a clip at a specific time point, creating two separate clips. |
| 113 | `razor_timeline_at_time` | Cuts across multiple tracks in a sequence at an absolute timeline time. If no track arrays are provided, all video and audio tracks are cut. |
| 114 | `duplicate_clip` | Duplicates a clip on the timeline. |
| 115 | `reverse_clip` | Reverses the playback of a clip. |
| 116 | `enable_disable_clip` | Enables or disables a clip on the timeline. |
| 117 | `replace_clip` | Replaces a clip on the timeline with another media item. |
| 118 | `get_clip_properties` | Gets detailed properties of a clip, INCLUDING current Motion values (opacity/scale/rotation/position). Position is returned both normalized (0..1) and in PIXELS (`motion.position`, using the sequence frame size) so you can verify or copy framing without exporting a frame. Pass sequenceId when the clip ID came from list_sequence_tracks for a non-active sequence. |
| 119 | `set_clip_properties` | Sets Motion properties of a clip (opacity, scale, rotation, position). |
| 120 | `set_clip_properties_batch` | Applies Motion properties (opacity/scale/rotation/position) to MANY clips in a single round-trip â€” the fast path for per-speaker framing across a whole rebuilt edit. ~50x faster than one set_clip_properties call per clip. Returns a per-clip result array; each result carries an `applied` map ({opacity,scale,rotation,position}) and `success` is true only when EVERY requested property was actually found and set (a missing Motion property is reported, not silently ignored). |
| 121 | `get_selected_clips` | Gets all currently selected clips in the specified sequence. |
| 122 | `rename_clip` | Premiere Pro expanded operation: rename clip. |
| 123 | `get_clip_speed` | Premiere Pro expanded operation: get clip speed. |
| 124 | `get_full_clip_info` | Premiere Pro expanded operation: get full clip info. |
| 125 | `get_timeline_gaps` | Premiere Pro expanded operation: get timeline gaps. |
| 126 | `get_timeline_summary` | Premiere Pro expanded operation: get timeline summary. |
| 127 | `select_clips_by_name` | Premiere Pro expanded operation: select clips by name. |
| 128 | `select_all_clips` | Premiere Pro expanded operation: select all clips. |
| 129 | `deselect_all_clips` | Premiere Pro expanded operation: deselect all clips. |
| 130 | `select_clips_in_range` | Premiere Pro expanded operation: select clips in range. |
| 131 | `select_disabled_clips` | Premiere Pro expanded operation: select disabled clips. |
| 132 | `remove_selected_clips` | Premiere Pro expanded operation: remove selected clips. |
| 133 | `get_total_clip_count` | Premiere Pro expanded operation: get total clip count. |
| 134 | `ripple_delete` | Premiere Pro expanded operation: ripple delete. |
| 135 | `roll_edit` | Premiere Pro expanded operation: roll edit. |
| 136 | `slide_edit` | Premiere Pro expanded operation: slide edit. |
| 137 | `slip_edit` | Premiere Pro expanded operation: slip edit. |
| 138 | `set_clip_speed_qe` | Premiere Pro expanded operation: set clip speed qe. |
| 139 | `overwrite_clip` | Premiere Pro expanded operation: overwrite clip. |
| 140 | `get_clip_adjustment_layer` | Premiere Pro expanded operation: get clip adjustment layer. |
| 141 | `set_clip_start_time` | Premiere Pro expanded operation: set clip start time. |
| 142 | `batch_rename_clips` | Premiere Pro expanded operation: batch rename clips. |
| 143 | `get_qe_clip_info` | Premiere Pro expanded operation: get qe clip info. |
| 144 | `get_clip_links` | Premiere Pro expanded operation: get clip links. |
| 145 | `nest_clips` | Premiere Pro expanded operation: nest clips. |

### 6. Motion, Transform & Keyframing (18 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 146 | `get_clip_at_position` | Gets the clip at a specific time position on a track. |
| 147 | `add_keyframe` | Adds a keyframe to a clip component parameter at a specific time. |
| 148 | `remove_keyframe` | Removes a keyframe from a clip component parameter at a specific time. |
| 149 | `get_keyframes` | Gets all keyframes for a clip component parameter. |
| 150 | `get_playhead_position` | Gets the current playhead (CTI) position in the specified sequence. |
| 151 | `set_playhead_position` | Sets the playhead (CTI) position in the specified sequence. |
| 152 | `build_motion_graphics_demo` | Generates clean demo stills, creates a sequence, lays the shots out on the timeline, adds dissolves, and applies subtle scale animation for a polished minimalist ad-style demo. |
| 153 | `get_source_monitor_position` | Premiere Pro expanded operation: get source monitor position. |
| 154 | `set_scale_to_frame_size` | Premiere Pro expanded operation: set scale to frame size. |
| 155 | `remove_keyframe_range` | Premiere Pro expanded operation: remove keyframe range. |
| 156 | `set_keyframe_interpolation` | Premiere Pro expanded operation: set keyframe interpolation. |
| 157 | `set_clip_position` | Premiere Pro expanded operation: set clip position. |
| 158 | `set_clip_scale` | Premiere Pro expanded operation: set clip scale. |
| 159 | `set_clip_rotation` | Premiere Pro expanded operation: set clip rotation. |
| 160 | `set_clip_anchor_point` | Premiere Pro expanded operation: set clip anchor point. |
| 161 | `set_clip_opacity` | Premiere Pro expanded operation: set clip opacity. |
| 162 | `set_uniform_scale` | Premiere Pro expanded operation: set uniform scale. |
| 163 | `set_scale_width_height` | Premiere Pro expanded operation: set scale width height. |

### 7. Audio Mixing & Dynamic Ducking (11 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 164 | `adjust_audio_levels` | Adjusts the volume (gain) of an audio clip on the timeline. |
| 165 | `detect_silence` | Analyzes a media file's audio for silent stretches using ffmpeg's silencedetect filter, run locally via child_process -- NOT via Premiere's scripting API, which has no audio-level/RMS reading capability at all (confirmed: every audio tool in this codebase only writes levels, never reads them). Requires ffmpeg. If it is missing, the result includes nextStep / installCommand: install ffmpeg on this machine (do not ask the user to do it by hand), then retry detect_silence once. This is DETECTION ONLY -- it does not cut or modify anything. Use the returned intervals with split_clip/ripple_delete/razor_timeline_at_time if you want to remove the silence. |
| 166 | `add_audio_keyframes` | Adds keyframes to audio levels for dynamic volume changes. |
| 167 | `setup_ducking` | High-level wrapper around add_audio_keyframes that builds a ducking curve from a base level + ducking windows. Computes 4 keyframes per window (pre-fade, duck-in, duck-out, post-fade) plus boundary keyframes at clip start/end. Replaces the manual "8 keyframes per video" pattern from Sprint 3. Times are clip-source-time absolute (same convention as add_audio_keyframes). |
| 168 | `apply_audio_effect` | Applies an audio effect to a clip. |
| 169 | `apply_audio_effect_to_all_clips` | Bulk: applies a single audio effect to ALL audio clips of a sequence in one ExtendScript call. Returns per-clip results. Saves N MCP roundtrips when calibrating or applying same chain. |
| 170 | `list_available_audio_effects` | Lists all available audio effects in Premiere Pro. |
| 171 | `list_available_audio_transitions` | Lists all available audio transitions in Premiere Pro. |
| 172 | `link_audio_video` | Links or unlinks audio and video components of a clip. |
| 173 | `set_clip_volume` | Premiere Pro expanded operation: set clip volume. |
| 174 | `set_clip_pan` | Premiere Pro expanded operation: set clip pan. |

### 8. Video Effects, Color Grading & Transitions (21 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 175 | `list_available_effects` | Lists all available video effects in Premiere Pro. |
| 176 | `list_available_transitions` | Lists all available video transitions in Premiere Pro. |
| 177 | `apply_effect` | Applies a visual or audio effect to a clip, identifies the exact newly created component, and verifies parameter readbacks. A Lumetri "Input LUT" string is a .cube or .3dl file path. |
| 178 | `crop_clip` | Crops a timeline clip using Premiere Pro's built-in Crop video effect. Reuses an existing Crop effect on the clip when present; otherwise adds one. Omitted parameters keep their current/default values. |
| 179 | `add_transition` | Adds a transition (e.g., cross dissolve) between two adjacent clips on the timeline. |
| 180 | `add_transition_to_clip` | Adds a transition to the beginning or end of a single clip. Check status and verified in the result: accepted_unverified means Premiere accepted the command but inspection could not prove the edit, so do not retry automatically. |
| 181 | `batch_add_transitions` | Adds a transition to all clip boundaries on a track. Useful for quickly adding cross dissolves or other transitions between every clip. |
| 182 | `color_correct` | Applies basic color correction adjustments to a video clip. |
| 183 | `apply_lut` | Applies a .cube or .3dl file as the Lumetri Color Input LUT on a clip. Returns failure when the file is missing or Premiere does not keep the path. |
| 184 | `set_color_label` | Sets the color label on a project item. |
| 185 | `get_color_label` | Gets the color label index of a project item. |
| 186 | `stabilize_clip` | Applies video stabilization to reduce camera shake. |
| 187 | `get_color_space` | Premiere Pro expanded operation: get color space. |
| 188 | `list_clip_effects` | Premiere Pro expanded operation: list clip effects. |
| 189 | `set_color_value` | Premiere Pro expanded operation: set color value. |
| 190 | `get_effect_properties` | Premiere Pro expanded operation: get effect properties. |
| 191 | `set_effect_property` | Premiere Pro expanded operation: set effect property. |
| 192 | `select_clips_by_color` | Premiere Pro expanded operation: select clips by color. |
| 193 | `copy_effects_between_clips` | Premiere Pro expanded operation: copy effects between clips. |
| 194 | `copy_effect_values` | Premiere Pro expanded operation: copy effect values. |
| 195 | `batch_apply_effect` | Premiere Pro expanded operation: batch apply effect. |

### 9. Markers, CTI Playhead & Navigation (20 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 196 | `verify_premiere_connection` | Readiness check for Premiere Pro and the MCP Bridge. Call this before any editing tool. If Premiere is installed and not running, this launches it and waits for the CEP panel, which auto-starts the bridge. If it fails, tell the user the nextStep and do not retry other tools. |
| 197 | `add_marker` | Adds a marker to the specified sequence for navigation or notes. The sequence does not have to be the active one. |
| 198 | `delete_marker` | Deletes a marker from the specified sequence. The sequence does not have to be the active one. |
| 199 | `update_marker` | Updates an existing marker's properties in the specified sequence. The sequence does not have to be the active one. |
| 200 | `list_markers` | Lists all markers in the specified sequence. The sequence does not have to be the active one. |
| 201 | `set_work_area` | Sets the work area in/out points for a sequence. |
| 202 | `get_work_area` | Gets the work area in/out points for a sequence. |
| 203 | `is_work_area_enabled` | Premiere Pro expanded operation: is work area enabled. |
| 204 | `set_clip_selection` | Premiere Pro expanded operation: set clip selection. |
| 205 | `link_selection` | Premiere Pro expanded operation: link selection. |
| 206 | `unlink_selection` | Premiere Pro expanded operation: unlink selection. |
| 207 | `set_source_in_out` | Premiere Pro expanded operation: set source in out. |
| 208 | `lift_selection` | Premiere Pro expanded operation: lift selection. |
| 209 | `extract_selection` | Premiere Pro expanded operation: extract selection. |
| 210 | `scene_edit_detection` | Premiere Pro expanded operation: scene edit detection. |
| 211 | `invert_selection` | Premiere Pro expanded operation: invert selection. |
| 212 | `get_clip_markers` | Premiere Pro expanded operation: get clip markers. |
| 213 | `get_clip_at_playhead` | Premiere Pro expanded operation: get clip at playhead. |
| 214 | `get_next_edit_point` | Premiere Pro expanded operation: get next edit point. |
| 215 | `move_playhead_to_edit` | Premiere Pro expanded operation: move playhead to edit. |

### 10. Captions, Subtitles & MOGRT Overlays (5 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 216 | `add_text_overlay` | Adds a text overlay from a Motion Graphics Template. Premiere cannot create titles from text alone â€” mogrtPath is required (a .mogrt file). Without it this tool fails immediately and must not be retried. Supports up to 4 text fields (text, text2, text3, text4) on the Nth AE.ADBE Text component. |
| 217 | `import_mogrt` | Imports a Motion Graphics Template (.mogrt) file into a sequence. |
| 218 | `import_mogrt_from_library` | Imports a Motion Graphics Template from a Creative Cloud Library. |
| 219 | `build_brand_spot_from_mogrt_and_assets` | Builds a branded ad assembly from real media assets, supports optional MOGRT overlay, and allows explicit clipPlan control. Default polish is optional so creative direction can come from LLM planning instead of hardcoded passes. |
| 220 | `get_mogrt_component` | Premiere Pro expanded operation: get mogrt component. |

### 11. Source Monitor & Playback Controls (9 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 221 | `open_in_source` | Premiere Pro expanded operation: open in source. |
| 222 | `close_source_monitor` | Premiere Pro expanded operation: close source monitor. |
| 223 | `close_all_source_clips` | Premiere Pro expanded operation: close all source clips. |
| 224 | `insert_from_source` | Premiere Pro expanded operation: insert from source. |
| 225 | `overwrite_from_source` | Premiere Pro expanded operation: overwrite from source. |
| 226 | `get_source_monitor_info` | Premiere Pro expanded operation: get source monitor info. |
| 227 | `play_timeline` | Premiere Pro expanded operation: play timeline. |
| 228 | `stop_playback` | Premiere Pro expanded operation: stop playback. |
| 229 | `play_source_monitor` | Premiere Pro expanded operation: play source monitor. |

### 12. Video Export, Media Encoder & Interchange (11 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 230 | `get_encoder_presets` | Discovers readable user Adobe Media Encoder .epr presets from local AME preset folders. Factory preset enumeration is not claimed complete. |
| 231 | `export_frame` | Exports a single frame from a sequence as an image file. |
| 232 | `add_to_render_queue` | Adds a sequence to the Adobe Media Encoder render queue. |
| 233 | `get_render_queue_status` | Reports whether render queue monitoring is available. This currently returns guidance for Adobe Media Encoder rather than live queue telemetry. |
| 234 | `export_as_fcp_xml` | Exports a sequence as Final Cut Pro XML. |
| 235 | `export_aaf` | Exports a sequence as an AAF file for interchange with other editing/audio applications. |
| 236 | `import_fcp_xml` | Imports a Final Cut Pro 7 XML (XMEML) file into the current project. Premiere creates a new sequence with the cuts/clips defined in the XML. The import requests Premiere UI suppression, but malformed or unsupported XML can still be rejected by Premiere. Use legacy FCP7 XML, not modern FCPXML 1.x from Final Cut Pro X. |
| 237 | `start_batch_encode` | Premiere Pro expanded operation: start batch encode. |
| 238 | `get_export_file_extension` | Premiere Pro expanded operation: get export file extension. |
| 239 | `export_omf` | Premiere Pro expanded operation: export omf. |
| 240 | `encode_file` | Premiere Pro expanded operation: encode file. |

### 13. Extended DOM & Advanced QE Commands (43 Commands)

| # | Command Name | Description & Action |
|---|--------------|----------------------|
| 241 | `search_tools` | Search the Premiere tool catalog with a BM25 natural-language query or a regex pattern, then call invoke_tool. Use this instead of expecting 280 editing tools in the MCP tool list. Empty query lists categories. Default 5 matches. |
| 242 | `get_tool_schema` | Return the full JSON input schema for one Premiere tool name from search_tools. After reading it, call invoke_tool. |
| 243 | `invoke_tool` | Run a Premiere tool by exact name. Use after search_tools. Hosts that only advertise the small always-on set cannot call trim_clip etc. as top-level MCP tools. |
| 244 | `get_capabilities` | Reports the local MCP runtime, installed bridge status, tool/resource/prompt catalog sizes, and supported versus experimental integration surfaces. Includes an npm update check: if update.available is true and not snoozed, give the user update.installCommand (or Later) before editing. Set checkConnection to true to run the read-only live Premiere connection check; otherwise no Premiere request is made. |
| 245 | `import_edl` | Reports that CMX 3600 EDL import is unavailable through this dialog-safe MCP server. Premiere's EDL API opens an interactive sequence/source-media dialog that blocks CEP. Use import_fcp_xml for unattended timeline interchange instead. |
| 246 | `import_folder` | Imports all media files from a folder into the current Premiere Pro project. |
| 247 | `consolidate_duplicates` | Consolidates duplicate media items in the project. |
| 248 | `manage_proxies` | Checks proxy status, attaches a proxy file, or gets the proxy path for a project item. |
| 249 | `undo` | Performs an undo operation in Premiere Pro. |
| 250 | `speed_change` | Changes the playback speed of a clip. |
| 251 | `detect_scene_edits` | Detects scene changes in selected clips and optionally adds cuts or markers. |
| 252 | `assemble_product_spot` | Builds a production-oriented promo timeline from real media assets. Supports either template defaults or an explicit clipPlan for LLM-directed pacing, transitions, motion, trims, and per-clip effects. |
| 253 | `get_graphics_white_luminance` | Premiere Pro expanded operation: get graphics white luminance. |
| 254 | `execute_extendscript` | Premiere Pro expanded operation: execute extendscript. |
| 255 | `evaluate_expression` | Premiere Pro expanded operation: evaluate expression. |
| 256 | `inspect_dom_object` | Premiere Pro expanded operation: inspect dom object. |
| 257 | `get_premiere_state` | Premiere Pro expanded operation: get premiere state. |
| 258 | `redo` | Premiere Pro expanded operation: redo. |
| 259 | `multiple_undo` | Premiere Pro expanded operation: multiple undo. |
| 260 | `get_version_info` | Premiere Pro expanded operation: get version info. |
| 261 | `match_frame` | Premiere Pro expanded operation: match frame. |
| 262 | `ping` | Premiere Pro expanded operation: ping. |
| 263 | `create_bars_and_tone` | Premiere Pro expanded operation: create bars and tone. |
| 264 | `set_transcode_on_ingest` | Premiere Pro expanded operation: set transcode on ingest. |
| 265 | `set_graphics_white_luminance` | Premiere Pro expanded operation: set graphics white luminance. |
| 266 | `set_offline` | Premiere Pro expanded operation: set offline. |
| 267 | `set_override_frame_rate` | Premiere Pro expanded operation: set override frame rate. |
| 268 | `set_override_pixel_aspect_ratio` | Premiere Pro expanded operation: set override pixel aspect ratio. |
| 269 | `set_start_time` | Premiere Pro expanded operation: set start time. |
| 270 | `attach_custom_property` | Premiere Pro expanded operation: attach custom property. |
| 271 | `capture_frame` | Premiere Pro expanded operation: capture frame. |
| 272 | `set_frame_blend` | Premiere Pro expanded operation: set frame blend. |
| 273 | `set_time_interpolation` | Premiere Pro expanded operation: set time interpolation. |
| 274 | `set_zero_point` | Premiere Pro expanded operation: set zero point. |
| 275 | `delete_preview_files` | Premiere Pro expanded operation: delete preview files. |
| 276 | `get_value_at_time` | Premiere Pro expanded operation: get value at time. |
| 277 | `set_blend_mode` | Premiere Pro expanded operation: set blend mode. |
| 278 | `batch_enable_disable` | Premiere Pro expanded operation: batch enable disable. |
| 279 | `set_poster_frame` | Premiere Pro expanded operation: set poster frame. |
| 280 | `set_anti_alias_quality` | Premiere Pro expanded operation: set anti alias quality. |
| 281 | `add_adjustment_layer` | Premiere Pro expanded operation: add adjustment layer. |
| 282 | `freeze_frame` | Premiere Pro expanded operation: freeze frame. |
| 283 | `consolidate_and_transfer` | Premiere Pro expanded operation: consolidate and transfer. |

---

## 6. End-to-End Production Standard Operating Procedure (SOP)

```
1. Script Breakdown: Break script into consecutive visual beats (Scene 01, Scene 02... Scene N).
2. RAVIX Flow Visuals: Prefix prompts with 'Scene XX: ...' and call flow_agent_generate.
3. WhisperX Alignment: Run video_pipeline.run_word_level_alignment on voiceover audio.
4. Deterministic Asset Sync: Rename downloaded files to scene_01.webp/mp4, scene_02.webp/mp4.
5. FFmpeg Assembly: Elastic-sync scene clips to WhisperX word boundaries; combine with voiceover.
6. Real-SFX / Earshot AI: Layer whooshes, impacts, and foley on verified scene cut boundaries.
7. Premiere Pro Handoff: Trigger premiere_same_edit_timeline to create editable native timeline.
8. Non-Destructive Render: Save final master as <PROJECT>_v1.mp4, <PROJECT>_v2.mp4.
```
