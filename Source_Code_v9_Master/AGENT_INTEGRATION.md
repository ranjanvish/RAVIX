# RAVIX agent integration

Codex runs through ravix-codex-bridge.cjs using the installed Codex App Server and existing account login. Do not revert to codex exec for interactive approvals. The installed schema uses sandbox `workspace-write`.

The bridge streams deltas, persists its own appserver session ID, and delivers approval requests to /agent-chat/approve. Only named read-only RAVIX status/guide tools are approved automatically. Other requests are shown in the panel. Never treat an approval error as a disconnected model or silently retry a media generation.

The 2026-10-31 live test completed flow_status with ready=true, then submitted exactly one sunflower image through flow_agent_generate. Receipt: eceaf289-f3b6-462c-8c73-3dd91e18aa60. Inspect that receipt before any new image submission.

Antigravity models are fetched with `agy models`. A fresh Sonnet test returned Individual quota reached; a Flash test timed out without generated tokens. These are not successful responses. Show result.error and finished_reason in the UI; do not claim authentication or catalog availability guarantees inference availability. Claude Code requires its own valid sign-in.

UI: model/effort toolbar at top, scrollable conversation, composer at bottom, explicit full-height iframe. Divider width is persisted locally. Never use scrollIntoView on messages because it can scroll the embedded document and hide its header.

FastBuild is the only executable deployment path. Compile success is not deploy success: inspect BUILD_OK and any rollback. Do not resubmit uncertain jobs after an update.