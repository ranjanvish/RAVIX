# RAVIX Flow to video workflow

These steps apply to Codex, Claude, Antigravity, and any agent using the RAVIX hub at `127.0.0.1:17841`.

1. Check `flow_status` and the current Google Flow HUD. Prepare one numbered prompt per scene with a consistent visual style. When Agent Mode is requested, submit the entire ordered batch once with `flow_agent_generate` and keep the returned `run_id`.
2. Poll that run. A timeout, page refresh, or capture failure does not prove generation failed. Inspect the existing run and live Flow cards before deciding to retry. Never create duplicate images merely because capture failed.
3. Match actual cards to scene prompts. Export with `flow_instant_action` `download_selected_zip`, explicit unique `indices` in scene order, and `expected_names` where available. Poll its `action_id`. It returns individual local files, measured dimensions, quality and per-card errors; the action name is historical and does not promise a ZIP.
4. Accept an export only when the count, order, names, dimensions, and files match the requested scenes. Prefer `source_resolution`; a `preview` or `partial` result needs review or a targeted retry. Treat `ok` on an outer transport envelope as insufficient: inspect the nested operation result.
5. Keep image assets and the voiceover in stable paths. Render the video, then check its video and audio streams, duration, portrait frame, scene order, captions, and at least representative frames. Deliver the actual playable file path.
6. For Premiere, use only RAVIX Studio bridge calls on the active original sequence. Check the live eye before edits, verify the nested edit result and timeline afterward, and save the original project. Do not create backup sequences or duplicate projects.

When the user asks for the finished video to appear as separately editable Premiere timeline elements, call the RAVIX `premiere_same_edit_timeline` workflow (`guide`, `plan`, `apply`). Its source and manifest contract live in `PremiereTimelineWorkflow/`.

For source changes, run the source checks, build with `FastBuild.cmd`, verify hub, browser extension, and Premiere connections after installation, and do not retain old source or executable backups. Claims of permanent reliability require repeatable live checks; unknown third-party UI changes must be reported rather than assumed fixed.


## Tesseract local editing
For private local video editing/rendering, call ravix_tesseract action=guide. Follow Tesseract/README.md, keep request IDs, poll jobs and inspect actual output. Premiere handoff still uses premiere_same_edit_timeline and must disclose unsupported effects.
