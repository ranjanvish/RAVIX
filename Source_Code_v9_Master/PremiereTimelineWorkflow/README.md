# RAVIX Premiere Same Edit Timeline

This folder owns the repeatable **same edit mode** handoff from a finished video to an editable Adobe Premiere Pro timeline. It is shared by Codex, Claude, Antigravity, and other agents through the RAVIX MCP tool `premiere_same_edit_timeline` and the local hub route `POST /premiere_editable_timeline`. Keep future Premiere timeline workflow changes in this folder; only registration and build wiring belong in the hub and build script.

## Trigger

When the user asks to put the created video **same to same in Premiere Pro**, **editable on the timeline**, or asks for every image, caption, audio, effect, or timing to be manually fixable, use this workflow. Do not place a single flattened MP4 and call it editable.

## Agent steps

1. Finish the reference video and keep its scene images, original voiceover, and a UTF-8 SRT file in stable paths. The video must have constant frame rate. Use `ffprobe` to confirm it plays before handoff.
2. Call `premiere_same_edit_timeline` with `mode=guide` to retrieve this guide and the schema from the running app. Write a manifest following `manifest.schema.json`. Scene `startFrame` and `endFrame` values are video-frame indices, contiguous from frame zero. Include the exact active Premiere project and sequence names. Use the source image for each scene, not a frame extracted from the flattened video. Use `targetVideoTrack` when a specific track is required; omit it to choose an existing empty track.
3. Call `premiere_same_edit_timeline` with `mode=plan`. Fix any reported missing file, scene gap, wrong project/sequence, unsupported frame rate, occupied target track, or caption-state conflict before applying.
4. Call the same tool with `mode=apply`. It matches Premiere sequence width, height, and frame rate to the reference video; inserts individual scenes with editable Motion keyframes, Lumetri Basic Correction, and Opacity fades; inserts the voiceover if A1 is empty; creates a native editable subtitle track from SRT; verifies scene boundaries; optionally removes an exact named flattened reference clip; and saves the original project.
5. Inspect the nested result. `ok=true` means the workflow's checks passed. If an operation fails midway, inspect the current timeline before retrying. A `caption_pending` receipt intentionally blocks automatic replay, avoiding duplicate captions.

## Manifest rules

- `referenceVideo` is the source of truth for fps, width, height, and frame count. RAVIX checks its actual stream with `ffprobe`; it does not trust a guessed 24/25/30 fps value. Variable-frame-rate input is rejected until rendered to constant frame rate.
- `startFrame`/`endFrame` are exact frames in that video. The final `endFrame` must equal the reference video's video-frame count. Audio may have a slightly longer sample tail.
- `zoomStart` defaults to the scale needed to fill the sequence from the image's original dimensions. `zoomEnd` defaults to 1.08 times that scale. Agents may supply exact values to reproduce their render.
- `saturation` defaults to 105 and `contrast` to 2, applied only to Lumetri's first (Basic Correction) matching properties. `fadeInFrames` and `fadeOutFrames` are optional. Other effects require an explicit extension to the schema and verified engine implementation; never silently claim unsupported effects were rebuilt.
- `captionSrt` is optional. When present, Premiere creates an editable subtitle track. The scripting bridge cannot reliably style individual captions, so preserve the rendered video as a visual reference and provide font/color/outline details beside the manifest for manual adjustment.
- `replaceFlattenedClipName` is optional. Only an exact name on a different video track is removed, after scenes and captions are verified. The source media stays in the project bin.

## Reliability policy

The active original project is edited directly. Do not create Premiere project or sequence backup copies. The tool refuses occupied or conflicting target tracks and does not duplicate a previously imported SRT when its state is uncertain. A successful HTTP or MCP envelope is not enough; check nested `ok`, actual sequence fps/size, scene counts and frame boundaries. Existing media, a disconnected panel, unsupported Premiere API behavior, or a future Premiere update can prevent exact reconstruction; report the specific failure rather than asserting 100% accuracy.
