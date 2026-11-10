# RAVIX Motion Studio

The HyperFrames tab embeds the installed HyperFrames editor inside RAVIX. Its project source stays on disk. The local RAVIX installation also contains an upstream source checkout under `HyperFrames by HeyGen/UpstreamSource/hyperframes-main`. This checkout is reference material: the running RAVIX editor uses the installed `node_modules/hyperframes` package and does not automatically execute the desktop app or upstream checkout.

The desktop app reference copy was removed during storage cleanup; the separately installed app remains at `%LOCALAPPDATA%/Programs/HyperFrames`. The upstream checkout is at commit `4f0bdfb520a7ccb54ca5a602936a3dd713089151` with 13,596 commits, an exact current-source archive, and all 550 unique Git LFS objects referenced across history. Two Unix symbolic links are represented by copied target directories in the extracted Windows tree; the source archive retains their original link entries. The current running RAVIX editor uses its separately installed HyperFrames 0.8.209 package, so the presence of the upstream source does not establish feature parity with the standalone desktop app.

## Agent contract

Use `ravix_hyperframes` on the existing `flow_connector_agent` server. HTTP fallback: POST JSON to `http://127.0.0.1:17841/hyperframes`. UI: `/hyperframes-ui`, also embedded in the main desktop dashboard's HyperFrames tab.

1. `guide`, `status`, `list`. Configure an existing CLI only if needed: `data:{cli:"absolute hyperframes.mjs",node:"absolute node.exe"}`.
2. `register` an existing project with `data:{path,name,workflow_run_id}` or `create` with a new folder path. Preserve the returned project ID.
3. `history`, `files`, then `read_file` before edits. `write_file` requires `data:{path,content,expected_sha256}`. Use the exact read hash; null is allowed only for a nonexistent file. Resolve conflicts by rereading and preserving manual changes.
4. `import_asset` copies an explicit source to a new name under assets. Generate new imagery/video with **RAVIX Flow** and save generation receipts. HyperFrames is the compositor, not the media generator.
5. `preview` starts/reuses the local editor and returns its URL. `timeline`, `check`, and `snapshot` inspect the actual project. Inspect output images and narration before approval. `render` runs checks first, then writes a uniquely named MP4 under renders. It never sets review approved.
6. Every mutation/CLI operation uses a unique `request_id`. Poll `job` with the returned `job_id`. Exact replay returns the original receipt; changed payload using the same ID is rejected. Failed/interrupted operations are never automatically replayed. Jobs persist across hub restarts; workers execute separately with hidden windows.

Sources, fonts, and media remain editable in the project. MP4 motion is baked; a Premiere import is not a native reconstruction of HTML animation. `workflow_run_id` associates the project for discovery; workflow scene submission and final approval remain separate explicit steps.

## Boundaries

- Registered project folders are trusted executable HTML projects. Register only user-authorized local projects. Source paths are constrained to that project; no arbitrary CLI/shell arguments are accepted.
- Local route follows RAVIX's loopback-origin policy. No cloud publishing or automatic generation purchase occurs.
- Writes use optimistic hashes and atomic replacement. Workers serialize operations for the same project. HyperFrames desktop edits are detected on the next read/write; no blanket multi-editor transaction guarantee.
- The UI does not run an independent LLM. Existing connected Codex/Antigravity agents control it through the MCP tool, like RAVIX Flow. If a client caches tools, reconnect its existing RAVIX server after an app update.
- Tests: request deduplication, changed-payload rejection, failed-launch receipts, path containment, edit conflicts, media overwrite rejection and render check gating.
