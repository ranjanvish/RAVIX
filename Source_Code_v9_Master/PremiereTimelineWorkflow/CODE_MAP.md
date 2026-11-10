# Premiere workflow code map

Start here for any future Premiere timeline feature. Record changes to the contract and this map whenever the implementation moves.

| Responsibility | Canonical source |
| --- | --- |
| Same Edit Timeline manifest validation, video probe, bridge orchestration, scene/effect/caption rebuild and verification | `PremiereTimelineWorkflow/RavixPremiereTimelineWorkflow.cs` |
| Trigger words, agent instructions and data contract | `PremiereTimelineWorkflow/README.md`, `AGENTS.md`, `manifest.schema.json` |
| MCP tool listing, `/premiere_editable_timeline` route and timeout | `Source_Code_v9_Master/HubServer.cs` |
| RAVIX Studio synchronous execution and nested result envelope | `Source_Code_v9_Master/PremiereInstantSyncBridge.cs` |
| Existing Premiere helper methods (`scanLiveEye`, `safeInsertMediaItem`, `transformAndAnimateClip`, `applyAndConfigureEffect`) | `Source_Code_v9_Master/PremiereEngine.cs`, deployed in `CEP_Extension_v9/jsx/premiere_god_v7.jsx` |
| User-facing Studio card and copied agent setup prompt | `Source_Code_v9_Master/ravix-dashboard.html`, `RAVIX.cs` |
| App build and safe install | repository root `FastBuild.cmd` / `FastBuild.ps1` |

Verified Premiere behavior:

- `sequence.getSettings().videoFrameRate` is a Time object. To change fps, create a **new** `Time`, set its ticks, assign it to `settings.videoFrameRate`, call `setSettings(settings)`, then read the settings again. Merely modifying the returned Time object's ticks appeared to succeed but left fps unchanged.
- The project used here was 25 fps before correction, not 24 fps. The reference video is 30 fps, 1080×1920, 650 frames. The live sequence now matches it; nine cuts were verified at exact 30 fps frame boundaries.
- `Lumetri Color` exposes several properties named Saturation and Contrast. Use the first exact names for Basic Correction. A broad substring match changed unrelated Lumetri sections.
- Native captions can be created from SRT with `sequence.createCaptionTrack(projectItem, 0, Sequence.CAPTION_FORMAT_SUBTITLE)`. The ExtendScript bridge does not reliably expose per-caption styling or track inspection, so the workflow guards against duplicate import and reports style as a manual finishing detail.
- Check both the bridge envelope and the nested action result. A successful HTTP status is not proof that the Premiere edit succeeded.
