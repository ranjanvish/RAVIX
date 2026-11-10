---
name: ravix-routing
description: Route Google Flow generation and Adobe Premiere Pro timeline tasks through the RAVIX ecosystem.
---

# RAVIX one-second routing constitution

1. **RAVIX (`RAVIX.exe`)** is the canonical desktop hub and HTTP server at `http://127.0.0.1:17841`. Compile only through `FastBuild.cmd`. Never build `*_Full_Setup.exe`, `*_Portable.zip`, or versioned `*_App.exe` files for normal updates.
2. **RAVIX Flow** is the browser extension for Google Flow image and video generation. Use `flow_generate` and `flow_get_job` or compatible existing generation tools.
3. **RAVIX Studio** is the Adobe Premiere Pro CEP extension (`com.ravix.studio`). `%APPDATA%\Adobe\CEP\extensions\RAVIXStudio` is a zero-copy NTFS junction to the workspace CEP source. For Premiere tasks call `http://127.0.0.1:17841/premiere_instant`, `/premiere_batch`, or `/premiere_eye`. Do not scan AppData or use Computer Use for routine Premiere work. Verify nested `ok` and live panel status before reporting success.
