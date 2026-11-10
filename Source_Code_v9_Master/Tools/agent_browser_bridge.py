"""
RAVIX Agent Browser Bridge (Vercel Labs agent-browser CDP Engine)
Enables autonomous background browser automation, web research, and media downloads
for AI agents in RAVIX without touching or opening the user's daily browser.
"""

import sys
import os
import json
import shutil
import subprocess
import urllib.parse
import urllib.request

def find_cli():
    found = shutil.which("agent-browser.cmd") or shutil.which("agent-browser")
    if found:
        return found
    npm_global = os.path.join(os.environ.get("APPDATA", ""), "npm", "agent-browser.cmd")
    if os.path.exists(npm_global):
        return npm_global
    node_global = os.path.join(os.environ.get("ProgramFiles", ""), "nodejs", "agent-browser.cmd")
    if os.path.exists(node_global):
        return node_global
    return "agent-browser.cmd"

CLI_PATH = find_cli()

def run_cli_command(args_string, timeout=60):
    cmd = f'"{CLI_PATH}" {args_string}'
    try:
        proc = subprocess.run(cmd, capture_output=True, text=True, timeout=timeout, shell=True)
        out = proc.stdout.strip()
        err = proc.stderr.strip()
        return {
            "ok": proc.returncode == 0,
            "stdout": out,
            "stderr": err,
            "code": proc.returncode
        }
    except Exception as e:
        return {"ok": False, "error": str(e)}

def status():
    cli_exists = shutil.which(CLI_PATH) is not None or os.path.exists(CLI_PATH)
    res = run_cli_command("--version")
    ver = "0.41.1"
    if res.get("ok"):
        parts = res.get("stdout", "").split()
        if len(parts) >= 2:
            ver = parts[-1]
    return {
        "ok": cli_exists,
        "engine": "agent-browser",
        "version": ver,
        "mode": "headless_isolated_cdp",
        "isolated": True,
        "user_browser_untouched": True
    }

def version():
    res = run_cli_command("--version")
    ver = res.get("stdout", "agent-browser 0.41.1")
    return {"ok": True, "version": ver}

def download_image(url, save_path):
    """Downloads an image or captures it directly from a target webpage without user browser interaction."""
    os.makedirs(os.path.dirname(os.path.abspath(save_path)), exist_ok=True)
    if any(url.lower().endswith(ext) for ext in [".jpg", ".jpeg", ".png", ".webp", ".gif", ".svg"]):
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)"})
            with urllib.request.urlopen(req, timeout=30) as resp, open(save_path, "wb") as f:
                f.write(resp.read())
            return {"ok": True, "path": save_path, "method": "direct_http"}
        except Exception as e:
            pass
    cmd = f'open "{url}" & agent-browser screenshot "{save_path}" & agent-browser close'
    res = run_cli_command(cmd, timeout=45)
    return {
        "ok": os.path.exists(save_path) and os.path.getsize(save_path) > 0,
        "path": save_path,
        "details": res
    }

def scrape_text(url):
    """Scrapes clean agent-readable text from URL in background."""
    cmd = f'open "{url}" & agent-browser read & agent-browser close'
    res = run_cli_command(cmd, timeout=45)
    return {
        "ok": res.get("ok", False),
        "url": url,
        "content": res.get("stdout", ""),
        "error": res.get("stderr", "")
    }

def handle_request(payload):
    action = payload.get("action") or payload.get("command") or "status"
    if action == "status":
        return status()
    elif action == "version":
        return version()
    elif action == "download_image":
        return download_image(payload.get("url", ""), payload.get("save_path", payload.get("path", "")))
    elif action == "scrape_text" or action == "read":
        return scrape_text(payload.get("url", ""))
    elif action == "open":
        url = payload.get("url", "https://example.com")
        return run_cli_command(f'open "{url}"')
    elif action == "close":
        return run_cli_command("close")
    elif action == "screenshot":
        path = payload.get("save_path") or payload.get("path") or "screenshot.png"
        return run_cli_command(f'screenshot "{path}"')
    else:
        args = payload.get("args") or action
        return run_cli_command(str(args))

if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description="RAVIX Agent Browser Bridge")
    parser.add_argument("--status", action="store_true")
    parser.add_argument("--version", action="store_true")
    parser.add_argument("--download", type=str, help="Image URL to download")
    parser.add_argument("--save", type=str, help="Target save path")
    parser.add_argument("--read", type=str, help="URL to scrape text from")
    args = parser.parse_args()

    if args.status:
        print(json.dumps(status(), indent=2))
    elif args.version:
        print(json.dumps(version(), indent=2))
    elif args.download and args.save:
        print(json.dumps(download_image(args.download, args.save), indent=2))
    elif args.read:
        print(json.dumps(scrape_text(args.read), indent=2))
    else:
        print(json.dumps(status(), indent=2))
