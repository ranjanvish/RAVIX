# RAVIX — ZERO-COPY SYMLINKED HYBRID MODE

> **COMPLETE CAPABILITIES SPECIFICATION**: Refer to [RAVIX_MASTER_TOOLKIT.md](file:///C:/Users/ranja/AppData/Local/Programs/RAVIX/RAVIX_MASTER_TOOLKIT.md) and [ravix_toolkit_catalog.json](file:///C:/Users/ranja/AppData/Local/Programs/RAVIX/Tools/ravix_toolkit_catalog.json) for the exhaustive, 100% verified documentation of all 16 Engines, 8 Modules, 31 Connector Tools, and 283 Adobe Premiere Pro Commands.

1. **RAVIX (`RAVIX.exe`)** is the one canonical desktop hub and HTTP server at `http://127.0.0.1:17841`. The production executable lives at `%LOCALAPPDATA%\Programs\RAVIX\RAVIX.exe`. Compile C# changes only with the workspace `FastBuild.cmd`; it compiles to a temporary staging file, swaps only after success, and rolls back on failed health checks. Never build or publish `*_Full_Setup.exe`, `*_Portable.zip`, or versioned `*_App.exe` files during updates.
2. **RAVIX Flow** is the Google Flow browser extension for AI image and video generation (`flow_generate`, `flow_get_job`, and existing compatible tools). Its source is `RAVIX/Chrome_Extension`.
3. **RAVIX Studio** is the Adobe Premiere Pro CEP extension with ID `com.ravix.studio` and folder `%APPDATA%\Adobe\CEP\extensions\RAVIXStudio`. That folder must be an NTFS directory junction to this workspace's `RAVIX/CEP_Extension_v9`. Edit the workspace files in place and then POST `http://127.0.0.1:17841/premiere_reload_jsx`; check the nested `ok` result. Do not copy CEP files into AppData.
4. For Premiere tasks, use the local `/premiere_instant`, `/premiere_batch`, and `/premiere_eye` bridge. A connected panel and a successful nested result are required to claim a timeline action succeeded. Do not scan AppData or use Computer Use for routine Premiere actions.

Do not retain old source or executable backups after a successful update. Keep model files and active project data intact. `FastBuild.cmd -ValidateOnly` checks source and install paths. Use `FixLinks.cmd` after moving the installed folder or workspace to repair the junction, shortcuts, and CSXS settings. HTTP 200 alone does not prove a connected Premiere panel or browser extension. Verify `/premiere_self_test`, `/premiere_brain?topic=all`, `/diag_text`, the Chrome bridge, and nested results after release.

## RAVIX ecosystem operating policy
- Never create Premiere project backups, sequence backup clones, or Save As copies for agent edits. Work on the active original project/timeline. Do not retain source-code repair backups. Do not change Adobe's own Auto Save settings.
- Use the canonical RAVIX hub at http://127.0.0.1:17841 and the registered RAVIX Studio bridge. Check nested results before claiming success.
- Undo/Redo stores at most six supported edits in memory (static Motion/Opacity and still-image insertion); native history is a fallback. It is not a guarantee that every Premiere operation is reversible.
- Default to flow_agent_generate for any image/video prompt count. Use flow_generate with mode=direct only for explicit Direct Mode requests. Poll the returned run_id. Do not switch modes, repeat a submission, or retry a timed-out edit automatically without checking its state.
- Existing MCP server key flow_connector_agent is a compatibility identifier for RAVIX.exe, not an old running application. Keep the key stable to preserve connected agents.

For word-level voice-over synchronization, follow WHISPERX_WORKFLOW.md and use video_pipeline.py with the exact spoken script. Never substitute approximate ASR timestamps after forced alignment fails.


## Non-Destructive Video Versioning & Scene Renaming Pipeline
1. Scene Renaming: When Google Flow Agent Mode finishes generating, all media assets must be matched to the 'Scene XX:' prefix in their prompts and renamed sequentially (scene_01.webp, scene_02.webp ... scene_N.webp).
2. Word-Level Sync: WhisperX forced alignment runs in parallel to extract exact word timings. Each numbered scene asset is locked to its corresponding time segment.
3. Versioning: NEVER overwrite an existing video render. Always name successive iterations as <PROJECT_NAME>_v1.mp4, <PROJECT_NAME>_v2.mp4, <PROJECT_NAME>_v3.mp4 until final approval.

## User output destination

User output preference (2026-11-19): Save all user-facing RAVIX deliverables to C:\Users\ranja\Downloads by default across Flow, video, speech and other tools. Pass that directory explicitly in each supported export or output_folder setting and verify the resulting path. Preserve existing project/source files and intermediate working data. Do not move or overwrite existing files automatically. If a module cannot honor the destination, report the limitation rather than claiming it was configured.


10. **RAVIX Footages Downloader (Quad-Core Engine)**:
    - Whenever the user asks to download footages, images, videos, reference media, or says **"RAVIX Footages Downloader"**:
    - **Do NOT fail or use standalone fragile fetchers.** Invoke the canonical Quad-Engine via `ravix-download "<URL>"`, `POST http://127.0.0.1:17841/download_media`, or MCP `ravix_download_media`.
    - Engine combines `yt-dlp` + `curl_cffi` (Cloudflare JA3 bypass) + `gallery-dl` + `FFmpeg`.
    - All output is saved deterministically to `C:\Users\ranja\Downloads`.
