# HyperFrames upstream source and installer record

- Upstream: https://github.com/heygen-com/hyperframes
- Commit: `8b1f88b3c06175f43fbdbe1af6e53933847cb195` (shallow snapshot, 2026-10-28)
- Source archive: `HyperFrames-source.zip`, 10,883 entries, including `LICENSE`, `README.md`, and `packages/`.
- SHA-256: `5E2BCF9E54DD9DAF7AD718DB32215B01D2BDF9B03F615DE6153A9E264B997786`.
- Upstream license: Apache-2.0. Preserve its LICENSE, notices and original attribution when publishing RAVIX integrations. Review package-level licenses separately before bundling dependencies.
- User-supplied installer: `C:\Users\ranja\Downloads\IDM Downloader\Programs\Install-HyperFrames.exe`, 282,046,032 bytes, SHA-256 `80CDB8C1D4C8F2A9474FBC4118D181EEBDD1A5221F0212B085FA027E51EB4BED`, valid Authenticode signature from HeyGen Technology Inc. It was inspected without executing it. RAVIX already has the canonical installed HyperFrames 0.8.188 engine.

The normal Windows checkout hit long paths. After the complete archive was verified, the partial checkout was removed. The ZIP above is the durable upstream copy. The running RAVIX editor uses the installed package, not this archive.

RAVIX bridge: `../HyperFramesIntegration/README.md`. Codex and Antigravity connect through `ravix_hyperframes` on the existing RAVIX MCP server. Measured local status latency on this host: median 139 ms and 90th percentile 144 ms over 10 HTTP requests. This measures transport/dispatch only; preview startup, media generation, and render take longer.
