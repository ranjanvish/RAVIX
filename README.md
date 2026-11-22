<p align="center">
  <img src="docs/images/ravix-logo.png" width="380" alt="RAVIX Ecosystem Logo" />
</p>

<h1 align="center">RAVIX: Next-Gen Creative AI Video Production & Automation Hub</h1>

<p align="center">
  <b>v10.0.144 — Master Production Release</b><br>
  Created & Developed by <b><a href="https://github.com/ranjanvish">Ranjan Vishwakarma (@ranjanvish)</a></b>
</p>

<p align="center">
  <a href="https://github.com/ranjanvish/RAVIX/releases/tag/v10.0.144"><img src="https://img.shields.io/badge/Release-v10.0.144-blue.svg?style=flat-square" alt="Version" /></a>
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-brightgreen.svg?style=flat-square" alt="Platform" />
  <img src="https://img.shields.io/badge/Runtime-.NET%204.8%20%7C%20Python%203.11-orange.svg?style=flat-square" alt="Runtime" />
  <img src="https://img.shields.io/badge/Adobe%20Premiere-CEP%2011%2B%20(v14.0--99.9)-blueviolet.svg?style=flat-square" alt="Premiere" />
  <img src="https://img.shields.io/badge/Google%20Flow-Chrome%20Ext%20V3-red.svg?style=flat-square" alt="Google Flow" />
</p>

---

## 🌟 Executive Overview

**RAVIX** is a unified, high-performance desktop hub and AI automation pipeline that bridges coding agents (Antigravity, Claude Code, Cursor, Codex), browser-based generative engines (Google Flow), and professional non-linear video editors (Adobe Premiere Pro).

With millisecond-accurate WhisperX forced audio alignment, zero-cost Google Flow browser automation, and surgical Premiere timeline telepathy, RAVIX transforms raw voiceovers and creative concepts into fully edited, sound-designed multi-track timeline sequences in minutes.

---

## 🖼️ User Interface & Visual Showcase

### 1. 🎛️ RAVIX Executive Control Dashboard
The main operational command deck displaying live hub diagnostics, MCP services, queue states, and component connections.

<p align="center">
  <img src="docs/images/ui-dashboard.png" width="100%" alt="RAVIX Dashboard" />
</p>

---

### 2. 🎬 Production Studio & Pipeline Workflow
Visual pipeline breakdown from script narration, word-boundary audio slicing, scene prompt generation, to media assembly.

<p align="center">
  <img src="docs/images/ui-workflow.png" width="100%" alt="Production Studio Workflow" />
</p>

---

### 3. 🎞️ Video Creator & Multi-Track Assembler
Automated timeline layout engine that chains scene assets with WhisperX timestamps and cinematic style presets.

<p align="center">
  <img src="docs/images/ui-video-creator.png" width="100%" alt="Video Creator UI" />
</p>

---

### 4. 📐 HyperFrames Motion & Layer Canvas
Visual canvas for layer composition, animation pacing, and custom frame transitions.

<p align="center">
  <img src="docs/images/ui-hyperframes.png" width="100%" alt="HyperFrames UI" />
</p>

---

### 5. ✂️ RAVIX Studio (Adobe Premiere Pro CEP Extension) & 🌐 RAVIX Flow (Google Flow)
Dual execution bridges connecting your NLE timeline directly with your browser generation session.

<p align="center">
  <img src="docs/images/ui-premiere-studio.png" width="45%" alt="RAVIX Studio CEP Panel" />
  &nbsp;&nbsp;&nbsp;&nbsp;
  <img src="docs/images/ui-flow-sidepanel.png" width="45%" alt="RAVIX Flow Side Panel" />
</p>

---

## 🏗️ Architecture & Component Repositories

| Component | Repository Link | Primary Function |
|---|---|---|
| **RAVIX Core & Desktop Hub** | [ranjanvish/RAVIX](https://github.com/ranjanvish/RAVIX) | Desktop C# Hub, MCP Server on `127.0.0.1:17841`, Python WhisperX engine. |
| **RAVIX Flow** | [ranjanvish/RAVIX-Flow](https://github.com/ranjanvish/RAVIX-Flow) | Manifest V3 Google Flow browser extension for Chrome & Brave. |
| **RAVIX Studio** | [ranjanvish/RAVIX-Studio](https://github.com/ranjanvish/RAVIX-Studio) | Adobe Premiere Pro CEP extension (`com.ravix.studio`) for timeline automation. |

---

## 🤖 AI Agent Replication & Instant Setup

If you or an AI agent (such as Antigravity, Claude, or Codex) need to recreate or run **RAVIX v10.0.144** identically:

1. Refer to **[`AI_AGENT_BLUEPRINT.md`](AI_AGENT_BLUEPRINT.md)** for complete end-to-end instructions.
2. Build the hub:
   ```cmd
   cd Source_Code_v9_Master
   FastBuild.cmd
   ```
3. Or download pre-compiled production binaries directly from **[GitHub Release v10.0.144](https://github.com/ranjanvish/RAVIX/releases/tag/v10.0.144)**:
   - `RAVIX.exe` (Production Hub)
   - `RAVIX.McpHost.exe` (MCP Host Engine)

---

## 📜 License

Copyright © 2026 Ranjan Vishwakarma. All rights reserved.  
Proprietary software developed and maintained by Ranjan Vishwakarma ([@ranjanvish](https://github.com/ranjanvish)).
