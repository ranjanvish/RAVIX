# RAVIX

RAVIX is the installed Windows desktop hub and local MCP server at `http://127.0.0.1:17841`. The canonical executable is `%LOCALAPPDATA%\Programs\RAVIX\RAVIX.exe`.

RAVIX Flow is the Google Flow browser extension. RAVIX Studio is the Premiere Pro CEP panel, connected through the `RAVIXStudio` junction. Their source folders are in this workspace's `RAVIX` vault.

For source updates, run the workspace `FastBuild.cmd`. It stages a build, swaps the fixed-name executable only after compilation succeeds, and restores the previous build if health checks fail. It does not produce installers or portable archives. Reload the browser extension after a manifest or service worker change. After CEP changes, POST `/premiere_reload_jsx` and check the nested `result.ok`.

The live connection checks are `GET /status`, `GET /premiere_self_test`, `GET /premiere_brain?topic=all`, and `GET /diag_text`. HTTP 200 alone does not establish that the browser extension or Premiere panel is connected.
