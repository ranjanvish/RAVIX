"""
RAVIX Agent Desktop Bridge (Vercel Labs agent-desktop UIA Engine)
Enables reliable native OS Computer Use and Windows UI Automation for AI Agents in RAVIX.
Operates native Premiere modals, file-picker dialogs, CapCut/DaVinci, and desktop apps.
"""

import sys
import os
import json
import shutil
import subprocess

def find_agent_desktop_cli():
    found = shutil.which("agent-desktop.cmd") or shutil.which("agent-desktop")
    if found:
        return found
    npm_global = os.path.join(os.environ.get("APPDATA", ""), "npm", "agent-desktop.cmd")
    if os.path.exists(npm_global):
        return npm_global
    node_global = os.path.join(os.environ.get("ProgramFiles", ""), "nodejs", "agent-desktop.cmd")
    if os.path.exists(node_global):
        return node_global
    return "agent-desktop.cmd"

CLI_PATH = find_agent_desktop_cli()

def run_agent_desktop(command, args=None, timeout=30):
    cmd = [CLI_PATH, command]
    if args:
        if isinstance(args, list):
            cmd.extend(args)
        else:
            cmd.append(str(args))
    try:
        proc = subprocess.run(cmd, capture_output=True, text=True, timeout=timeout, shell=True)
        out = proc.stdout.strip()
        err = proc.stderr.strip()
        if out:
            try:
                return json.loads(out)
            except Exception:
                return {"ok": proc.returncode == 0, "output": out, "error": err}
        return {"ok": proc.returncode == 0, "error": err or f"Process exited with {proc.returncode}"}
    except Exception as e:
        return {"ok": False, "error": str(e)}

def status():
    res = run_agent_desktop("status")
    return res

def version():
    res = run_agent_desktop("version")
    return res

def snapshot(app=None, compact=True):
    args = []
    if app:
        args.extend(["--app", app])
    if compact:
        args.append("--compact")
    return run_agent_desktop("snapshot", args)

def find_element(role=None, name=None, value=None, text=None):
    args = []
    if role:
        args.extend(["--role", role])
    if name:
        args.extend(["--name", name])
    if value:
        args.extend(["--value", value])
    if text:
        args.extend(["--text", text])
    return run_agent_desktop("find", args)

def click(ref):
    return run_agent_desktop("click", [f"'{ref}'" if not ref.startswith("'") else ref])

def type_text(ref, text_value, headed=True):
    args = [f"'{ref}'" if not ref.startswith("'") else ref, text_value]
    if headed:
        args.append("--headed")
    return run_agent_desktop("type", args)

def press_key(key_combo):
    return run_agent_desktop("press", [key_combo])

def list_windows(app=None):
    args = ["--app", app] if app else []
    return run_agent_desktop("list-windows", args)

def list_apps():
    return run_agent_desktop("list-apps")

def focus_window(app_name):
    return run_agent_desktop("focus-window", ["--app", app_name])

def handle_request(payload):
    cmd = payload.get("command") or payload.get("action") or "status"
    args = payload.get("args") or []
    if cmd == "status":
        return status()
    elif cmd == "version":
        return version()
    elif cmd == "snapshot":
        return snapshot(payload.get("app"), payload.get("compact", True))
    elif cmd == "click":
        return click(payload.get("ref", ""))
    elif cmd == "type":
        return type_text(payload.get("ref", ""), payload.get("text", ""), payload.get("headed", True))
    elif cmd == "press":
        return press_key(payload.get("key", payload.get("keys", "return")))
    elif cmd == "list_windows" or cmd == "list-windows":
        return list_windows(payload.get("app"))
    elif cmd == "list_apps" or cmd == "list-apps":
        return list_apps()
    elif cmd == "focus_window" or cmd == "focus-window":
        return focus_window(payload.get("app", ""))
    else:
        return run_agent_desktop(cmd, args)

if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description="RAVIX Agent Desktop Bridge")
    parser.add_argument("--status", action="store_true", help="Get engine status")
    parser.add_argument("--version", action="store_true", help="Get engine version")
    parser.add_argument("--command", type=str, help="Execute specific command")
    parser.add_argument("--app", type=str, help="Target application name")
    parser.add_argument("--ref", type=str, help="Target element ref ID")
    parser.add_argument("--text", type=str, help="Text to type")
    args = parser.parse_args()

    if args.status:
        print(json.dumps(status(), indent=2))
    elif args.version:
        print(json.dumps(version(), indent=2))
    elif args.command:
        payload = {"command": args.command, "app": args.app, "ref": args.ref, "text": args.text}
        print(json.dumps(handle_request(payload), indent=2))
    else:
        print(json.dumps(status(), indent=2))
