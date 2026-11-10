# RAVIX Reference Director

Reference images/video → measured evidence → editable shot recipe → sample → compare/review → selective repair → full composition.

This feature is installed in Video Creator's **Reference Director** tab. It uses the same saved projects, attachments, verified word timings, Flow media, HyperFrames/Tesseract source projects and final delivery workflow as RAVIX. The local compositor is implemented in `reference_director.py`; the existing `/workflow` endpoint and `ravix_workflow` MCP tool expose all `director_*` actions.

## What is automatic

- Reference frame extraction with timestamps and contact sheets, candidate scene cuts, palette/luminance/contrast measurements and audio energy onset candidates.
- Recipe validation, exact-frame image/video composition, contain/cover layout, background color, media scale/position, still zoom, fades and timed ASS text layers. Unicode/Hindi shaping uses FFmpeg/libass and the selected installed font.
- Preview audio uses the original narration and selected soundtrack layers. Source clip audio is muted.
- Sample-first workflow, diagnostic side-by-side comparisons, verified per-shot cache reuse, retry limits, persistent request receipts and project versioning.
- Reusable reviewed style packs (no media, source paths or narration); editable recipe/ASS/source export alongside existing video/Premiere exports.

## What still needs the connected agent or user

Semantic understanding, camera/action interpretation, character identity and asset selection require actual inspection. A still image cannot establish movement. The initial plan is a draft and must be edited; candidate cuts can be false positives.

Flow/HyperFrames/Tesseract labels describe the intended asset provider. They do not invoke a model automatically. The connected agent uses the existing tools, saves actual job IDs and binds verified result files to the recipe. RAVIX does not ship a new trained video model or a universal style-cloning model.

The compositor supports a bounded subset of effects. Complex masks, 3D animation, transitions and camera reconstruction should be authored in the existing composition/generation tools. Their output can be used as a scene asset. Preserve their project_source attachments.

Comparison metrics are diagnostics, not an aesthetic similarity score. Review requires actual visual findings for every rendered shot and explicit audio review. No arbitrary-reference pixel-perfect guarantee is made.

## Workflow

1. Select an existing aligned project and choose **इस project से नई Director version**, or create a new project with style_reference and voiceover attachments. Forking rechecks attachment/audio hashes and reuses exact alignment without modifying the original project.
2. Configure `same_look`, `same_edit` or `recreate_scene`. Analyze references and inspect the returned images and original intervals.
3. Submit `director_observe` with reference ID, interval, category, basis, description and confidence. Frames alone must not be labelled a complete video inspection.
4. Run `director_plan` after alignment/scenes, then submit `director_recipe` with real assets and desired controls. Same Look uses the whole reference as a look source; Same Edit/Recreate suggest candidate intervals. Narration boundaries remain authoritative.
5. `director_render` with `scope=sample`, then `director_compare`. Submit `director_review` with current render_id, audio_checked, overall findings and per-shot pass/findings.
6. `director_repair` applies exact changes to selected shots, resets approval, and enforces repair limits. Re-rendering reuses unchanged verified caches. No-op repairs fail instead of consuming time on identical renders.
7. An approved sample unlocks `scope=full`. Review all full-render shots. Approved full compositions become normal workflow assets. `advance` and the existing final review/export complete delivery.

Call `director_guide` for the API contract. `next` includes a `reference_director` instruction. All mutations require a unique request_id; poll the job returned by the host. After a transport timeout inspect that job/receipt before retrying.

## Recipe controls

Every shot has `scene_id`, `renderer`, `asset`, `reference`, `background`, `fit`, `media_scale` (0.2–1), `position` ([0–1,0–1] of available padding), `zoom` ([1–1.6,1–1.6], stills only), `fade_seconds` and `text_layers`.

Text layers contain exact `text`, relative `start`/`end` seconds, normalized `x`/`y`, font family, size, color, outline, animation (`none`, `fade`, `rise`) and fade_ms. Narration-derived captions must use existing aligned words. Check glyphs and overflow in rendered frames.

## Editability

Recipe and ASS layers are editable and can be rendered again. Delivered scene MP4s have composition effects baked in. Existing Premiere adapters determine which elements transfer natively; this feature does not claim native Premiere reconstruction of every effect. Premiere panel connectivity is separate from local rendering.

## Cost and resource controls

No generation budget is invented. Optional generation_budget uses one caller-selected consistent cost unit; the connected agent must check it before submitting paid work. director_job_receipt records actual provider jobs and reserved cost; it does not dispatch them. Unknown prices require explicit acknowledgement. Reference analysis is limited to 12 references, 10 minutes each and 240 sampled frames each. External tools have their own runtime/cost limits.

## Tests

`python ReferenceDirector/test_director.py`

Tests generate synthetic media and cover real FFmpeg/ASS rendering, sample/full gates, comparison, selective cache invalidation, repeat limits, image-motion rejection, cost receipts, immutable request IDs, versioning, normal final rendering and Premiere package export. Synthetic test approvals never approve user projects.

## Public source package

The public package contains the new standalone engine and CLI, documentation and tests. It excludes RAVIX user projects, private media, API keys, model weights, installed binaries, proprietary renderer bundles and local absolute paths. External providers are optional integrations with their own terms. Publishing the entire RAVIX application is a separate release decision.
