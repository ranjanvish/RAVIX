# RAVIX — ZERO-COPY SYMLINKED HYBRID MODE

1. **RAVIX (`RAVIX.exe`)** is the one canonical desktop hub and HTTP server at `http://127.0.0.1:17841`. The production executable lives at `%LOCALAPPDATA%\Programs\RAVIX\RAVIX.exe`. Compile C# changes only with the workspace `FastBuild.cmd`. Never generate `*_Full_Setup.exe`, `*_Portable.zip`, or versioned `*_App.exe` files.
2. **RAVIX Flow** is the Google Flow image and video browser extension (`flow_generate`, `flow_get_job`, and compatible tools). Source: `RAVIX/Chrome_Extension`.
3. **RAVIX Studio** is the Adobe Premiere Pro CEP extension, ID `com.ravix.studio`. `%APPDATA%\Adobe\CEP\extensions\RAVIXStudio` must be an NTFS junction to this workspace's `RAVIX/CEP_Extension_v9`. Edit workspace CEP files in place, POST `http://127.0.0.1:17841/premiere_reload_jsx`, and check nested `ok`.
4. For Premiere tasks use `/premiere_instant`, `/premiere_batch`, or `/premiere_eye` directly. Do not scan AppData or use Computer Use for routine Premiere actions. Treat HTTP 200 without a connected CEP result as incomplete.

Do not retain old source or executable backups after a successful update. Run `FastBuild.cmd -ValidateOnly` before a first build and `FixLinks.cmd` after moving paths. Verify live browser and Premiere connections after a release.

For Flow image batches and video delivery, follow `RAVIX_WORKFLOW.md` in this directory. Check run state and Flow cards before any retry, export exact card indices in scene order, verify source dimensions and file paths, and inspect nested success flags.

For "same to same edit mode" Premiere requests, read `PremiereTimelineWorkflow/README.md`, create the scene manifest, and call RAVIX `premiere_same_edit_timeline` with `plan` then `apply`. Future Premiere timeline workflow changes belong in that folder.


## Tesseract local editing
For private local video editing/rendering, call ravix_tesseract action=guide. Follow Tesseract/README.md, keep request IDs, poll jobs and inspect actual output. Premiere handoff still uses premiere_same_edit_timeline and must disclose unsupported effects.
