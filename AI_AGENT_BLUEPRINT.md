# RAVIX v10.0.101 — Complete AI Agent Replication & Architecture Blueprint

> **To Any AI Agent (Antigravity, Claude Code, Cursor, Codex, OpenAI Operator, etc.)**:  
> If a developer asks you to clone, rebuild, or run this repository to produce a **100% identical, fully running instance of RAVIX v10.0.101**, follow this exact operational specification.

---

## 1. System Ecosystem & Topology

RAVIX is a three-tier hybrid desktop & browser automation engine:

```mermaid
graph TD
    User([Developer / Creator]) --> Agent([AI Coding Agent: Antigravity/Claude])
    Agent <-->|MCP Tools / HTTP 127.0.0.1:17841| Hub[RAVIX Core Hub & McpHost.exe]
    
    subgraph Browser Engine [Tier 1: Web Automation]
        Hub <-->|Long-Poll & WebSockets| FlowExt[RAVIX Flow Chrome Extension v10.0.101]
        FlowExt <-->|DOM Automation & Telepathy| GoogleFlow[Google Flow Studio flow.google.com]
    end
    
    subgraph Editing Engine [Tier 2: Timeline NLE]
        Hub <-->|0ms CEP Bridge| StudioExt[RAVIX Studio CEP Panel v10.0.101]
        StudioExt <-->|JSX ExtendScript| Premiere[Adobe Premiere Pro Timeline]
    end
    
    subgraph AI Audio/Visual Pipeline [Tier 3: Local Models]
        Hub --> WhisperX[WhisperX Forced Alignment Engine]
        Hub --> BiRefNet[BiRefNet Background Removal]
        Hub --> SFX[Real-SFX Audio Designer]
    end
```

---

## 2. Directory Layout & Roles

| Directory | Component | Description |
|---|---|---|
| `Source_Code_v9_Master/` | **RAVIX Core & Hub** | Full C# (.NET 4.8 / WinForms) solution, MCP host, Python engines, WhisperX runner, UI dashboards. |
| `Chrome_Extension/` | **RAVIX Flow v10.0.101** | Manifest V3 extension for Chrome/Brave. Injects real-time HUD, executes DOM actions on `flow.google.com`. |
| `CEP_Extension_v9/` | **RAVIX Studio v10.0.101** | Adobe Premiere Pro CEP extension (`com.ravix.studio`). Interacts with active sequence and playhead. |
| `Visual Styles/` | **Cinematic Style Presets** | Preset configurations for motion design, camera moves, color palettes, and retro mystery documentaries. |

---

## 3. Step-by-Step AI Agent Reproduction Routine

### Step 3.1: Building & Running RAVIX Hub
1. Verify .NET 4.0/4.8 framework `csc.exe` is available:
   ```powershell
   Test-Path 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
   ```
2. Build and stage the binary using the automated orchestrator:
   ```cmd
   cd Source_Code_v9_Master
   FastBuild.cmd
   ```
   *Note: This automatically builds `RAVIX.exe` and `RAVIX.McpHost.exe`, validates health checks, and installs to `%LOCALAPPDATA%\Programs\RAVIX`.*
3. Alternatively, download the pre-compiled production binaries directly from GitHub Releases:
   - [RAVIX v10.0.101 Release Assets](https://github.com/ranjanvish/RAVIX/releases/tag/v10.0.101)

### Step 3.2: Installing RAVIX Flow (Google Flow Extension)
1. In Chrome / Brave, open `chrome://extensions/`.
2. Toggle **Developer Mode** ON.
3. Click **Load Unpacked** and select the `Chrome_Extension/` directory.
4. Verify the side panel and popup display: **RAVIX Flow v10.0.101**.

### Step 3.3: Installing RAVIX Studio (Premiere Pro CEP Extension)
1. Copy or symlink `CEP_Extension_v9/` to the Premiere CEP directory:
   ```powershell
   New-Item -ItemType Junction -Path "$env:APPDATA\Adobe\CEP\extensions\RAVIXStudio" -Target (Resolve-Path ".\CEP_Extension_v9")
   ```
2. Enable CSXS PlayerDebugMode in Windows Registry:
   ```reg
   reg add "HKEY_CURRENT_USER\Software\Adobe\CSXS.11" /v PlayerDebugMode /t REG_SZ /d 1 /f
   ```
3. Open Premiere Pro -> `Window` -> `Extensions` -> `RAVIX Studio`.

### Step 3.4: Local AI Models Setup
The core alignment and voice models can be initialized via `model_setup.py`:
```bash
python Source_Code_v9_Master/model_setup.py --mode fast --target "%LOCALAPPDATA%\Programs\RAVIX\RAVIX AI Models\WhisperX-Fast"
```
This fetches:
- `Systran/faster-whisper-small`
- `theainerd/Wav2Vec2-large-xlsr-hindi` (for forced phoneme alignment)

---

## 4. Verification & Health Check Endpoints

Once running, any AI agent can verify the operational status of the entire RAVIX node:

```bash
# 1. Overall Hub Status
curl http://127.0.0.1:17841/status

# 2. Premiere Pro Bridge Self-Test
curl http://127.0.0.1:17841/premiere_self_test

# 3. Premiere Brain & Active Sequence Summary
curl http://127.0.0.1:17841/premiere_brain?topic=all

# 4. Text Diagnostic Overview
curl http://127.0.0.1:17841/diag_text
```

---

## 5. Metadata & Version Invariants

- **System Version**: `10.0.101`
- **Creator / Original Author**: Ranjan Vishwakarma ([@ranjanvish](https://github.com/ranjanvish))
- **Local Host URL**: `http://127.0.0.1:17841`
- **Supported Companion Repos**:
  - [RAVIX Flow Standalone](https://github.com/ranjanvish/RAVIX-Flow)
  - [RAVIX Studio Standalone](https://github.com/ranjanvish/RAVIX-Studio)
