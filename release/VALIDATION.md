# Release 10.0.148 validation

Validated on Windows on 2026-12-02:

- Application and installer C# compilation succeeded.
- Installer extracted to an empty directory without running installation.
- All 1,042 application payload files matched SHA-256 manifest entries.
- Files-only installation into a workspace directory matched every payload hash.
- Corrupt payload was rejected before creating the installation destination.
- New compiled MCP executable initialized and listed 33 tools, including
  `flow_generate`, against the existing live 10.0.147 hub.
- Existing chat performance (3) and image-grid (2) regression tests passed.
- Modified Python model update module parsed successfully.

Packaging uses the same FastBuild compiler/source list as live updates, with a
new compile-only output path. It rebuilds VideoTools from tracked source.
The installer checksum implementation uses .NET directly so it also works when
PowerShell module discovery does not expose `Get-FileHash`.

Limits: no clean Windows VM, interactive Start Menu/CEP registration test, new
cloud generation, paid account operation, or all-model download test was run.
The MCP check verifies the newly compiled stdio host, not a replacement live hub.
Optional upstream packages are not fully locked. See the reproduction guide.
An unsigned installer checksum verifies file integrity, not publisher identity.
