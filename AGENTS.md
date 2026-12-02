# Reproduce this RAVIX release

Read `AI_AGENT_BLUEPRINT.md` and `release/GETTING_STARTED.txt` first.
Use `python release/build.py` on Windows to build from a fresh checkout. It uses
`Source_Code_v9_Master/FastBuild.cmd`'s PowerShell implementation in compile-only
mode and requires no existing RAVIX installation. Never run a live update merely
to produce a release. Build outputs belong in `dist/` and are not Git source.

The user's explicit request to build/publish an installer takes precedence over
older nested instructions that prohibit installer artifacts during routine app
updates. Preserve existing projects, models, credentials and agent settings.
Do not publish private browser profiles, tokens, signing keys or runtime data.
Do not claim model/account availability from the application build alone.

Use the tagged release for replication; `main` may advance. Read nested AGENTS.md
before changing a component. Installation and external generation are separate
actions. Merge MCP configuration; never overwrite unrelated servers.
