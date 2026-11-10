# RAVIX: Next-Gen Creative AI Automation Ecosystem

> **Created & Developed by**: Ranjan Vishwakarma ([@ranjanvish](https://github.com/ranjanvish))  
> **Master Repository**: [https://github.com/ranjanvish/RAVIX](https://github.com/ranjanvish/RAVIX)  
> **Local MCP Hub**: `http://127.0.0.1:17841`

---

## 🚀 Overview

**RAVIX** is a unified, high-performance desktop hub and AI automation pipeline that bridges coding agents (Antigravity, Claude Code, Cursor, Codex), browser-based generative engines (Google Flow), and professional non-linear video editors (Adobe Premiere Pro).

### Architecture & Components

The RAVIX platform consists of three core components:

1. **RAVIX Core & Desktop Hub (`Source_Code_v9_Master`)**
   - High-throughput Windows desktop hub and Model Context Protocol (MCP) server running on `http://127.0.0.1:17841`.
   - WhisperX forced audio alignment pipeline for millisecond-accurate word timing.
   - Intelligent visual style directors, prompt engineers, and automated multi-track video assemblers.

2. **RAVIX Flow (`Chrome_Extension`)** — [Standalone Repo](https://github.com/ranjanvish/RAVIX-Flow)
   - Chrome / Brave Browser extension bridging active Google Flow sessions directly with AI agents.
   - Real-time DOM automation, live HUD overlay, prompt queueing, and media download automation.

3. **RAVIX Studio (`CEP_Extension_v9`)** — [Standalone Repo](https://github.com/ranjanvish/RAVIX-Studio)
   - Adobe Premiere Pro CEP extension (`com.ravix.studio`).
   - Surgical timeline telepathy, automated sequence creation, clip placement, and marker alignment directly in active sequences.

---

## 📁 Repository Structure

```text
RAVIX/
├── CEP_Extension_v9/       # Adobe Premiere Pro CEP Extension (RAVIX Studio)
├── Chrome_Extension/       # Manifest V3 Google Flow Browser Extension (RAVIX Flow)
├── Source_Code_v9_Master/  # RAVIX Desktop Hub, C# Solution, Python Engines & MCP
├── Visual Styles/          # Production visual styles and cinematic presets
├── README.md               # Master ecosystem documentation
└── .gitignore              # Environment and large binary ignore rules
```

---

## 🛠️ Quick Start & Build

### Compiling & Deploying RAVIX Hub
To compile the C# solution and deploy to `%LOCALAPPDATA%\Programs\RAVIX`:
```cmd
cd Source_Code_v9_Master
FastBuild.cmd
```

### Verifying Services
```bash
# Check Hub Health
curl http://127.0.0.1:17841/status

# Check Premiere Bridge
curl http://127.0.0.1:17841/premiere_self_test
```

---

## 📜 License

Copyright © 2026 Ranjan Vishwakarma. All rights reserved.  
Proprietary software licensed for personal, creative, and professional video production automation.
