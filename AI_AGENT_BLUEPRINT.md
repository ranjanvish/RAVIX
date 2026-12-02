# RAVIX 10.0.148: agent reproduction guide

## Start here

Use the tag `v10.0.148` to reproduce this release. The main branch can change.
This release includes the current 10.0.147 application sources plus local model,
HyperFrames and chat fixes, and a fresh-checkout build and installer pipeline.

```powershell
git clone --branch v10.0.148 https://github.com/ranjanvish/RAVIX.git
cd RAVIX
python release/build.py
```

Requirements: Windows x64, Python 3.10+, Git, Windows PowerShell and the .NET
Framework compiler at `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.
The app requires .NET Framework 4.8 and the Microsoft Edge WebView2 runtime.
WebView2 SDK DLLs are included in source. No previous RAVIX install is needed.

Build outputs: `dist/10.0.148/RAVIX-Setup-v10.0.148.exe`, `SHA256SUMS.txt`, and
`package/payload-manifest.json`. The manifest hashes every installed payload file.
The build never reads the developer's installed application. VideoTools resources
are regenerated from the repository. The MCP host is compiled from the same
source as the hub, not copied from an old private binary.

## Install and connect

Follow [GETTING_STARTED.txt](release/GETTING_STARTED.txt) for the installer,
Flow/Speech browser extensions, Premiere CEP junction, and MCP configuration.
The installer supports `--extract EMPTY_DIRECTORY` for inspection and its
`Install.ps1 -FilesOnly -InstallRoot PATH` stages files without Windows integration.
Normal installation creates the Start Menu shortcut and Premiere junction.
It refuses live upgrades and incompatible existing junction layouts.

For Codex, merge a `flow_connector_agent` server into your config using the
absolute installed `RAVIX.McpHost.exe` path and args `["--mcp-host", "Codex"]`.
For Claude use the same command with args `["--mcp-host", "Claude"]` in
`mcpServers`. Preserve unrelated settings. Never commit account tokens.

## Scope and external dependencies

The repository reproduces the tagged application code and bundled assets.
It does not reproduce private browser logins, Google credits, user projects,
downloaded model weights, hardware, Adobe licenses or nondeterministic AI output.
Optional Python/Node/model dependencies currently use upstream installers; they
are not all locked to immutable versions. Consequently a full workstation with
every optional model cannot honestly be called byte-for-byte reproducible.

Use AI Models to install optional engines. Install Python 3.11, Node.js/npm and
FFmpeg for relevant workflows. The Beast downloader integration additionally
needs its separate CLI; its legacy developer-path configuration is not portable.
External integrations must report their own connection and health status.

## Verification

Check installer SHA256 before running. Check all payload hashes after extraction.
Test `/status`, MCP `initialize` and `tools/list`. Check the browser bridge and
Premiere nested connection results separately. HTTP 200 alone is insufficient.
See `release/VALIDATION.md` for what was actually exercised for this release.

## Source layout

- `Source_Code_v9_Master`: hub, MCP, Python engines, UI, module integrations.
- `Chrome_Extension`: Flow browser extension.
- `CEP_Extension_v9`: Premiere panel.
- `release`: source build, installer, setup guide and validation.

Release packaging is distinct from live app updates. `FastBuild.cmd` without
`-CompileOnly` remains the existing live update path and requires an installation.
Use `release/build.py` for new machines and publishing.
