"""
RAVIX Agent Skills Bridge (Vercel Labs skills CLI & skills.sh Ecosystem)
Enables searching, installing, and managing modular AI Agent Skills (SKILL.md)
for Antigravity, Codex, and RAVIX automated workflows.
"""

import sys
import os
import json
import shutil
import subprocess

def find_cli():
    found = shutil.which("skills.cmd") or shutil.which("skills")
    if found:
        return found
    npm_global = os.path.join(os.environ.get("APPDATA", ""), "npm", "skills.cmd")
    if os.path.exists(npm_global):
        return npm_global
    node_global = os.path.join(os.environ.get("ProgramFiles", ""), "nodejs", "skills.cmd")
    if os.path.exists(node_global):
        return node_global
    return "skills.cmd"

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
    ver = "1.7.6"
    if res.get("ok"):
        ver = res.get("stdout", "1.7.6").strip()
    return {
        "ok": cli_exists,
        "engine": "agent-skills",
        "version": ver,
        "ecosystem": "skills.sh",
        "supported_agents": ["antigravity", "codex", "claude-code", "cursor"]
    }

def version():
    res = run_cli_command("--version")
    ver = res.get("stdout", "1.7.6").strip()
    return {"ok": True, "version": ver}

def list_skills():
    res = run_cli_command("list")
    return {"ok": res.get("ok", False), "skills": res.get("stdout", "")}

def find_skills(query):
    res = run_cli_command(f'find "{query}"')
    return {"ok": res.get("ok", False), "results": res.get("stdout", "")}

def add_skill(skill_spec):
    res = run_cli_command(f'add "{skill_spec}" -y')
    return {"ok": res.get("ok", False), "output": res.get("stdout", ""), "error": res.get("stderr", "")}

def handle_request(payload):
    action = payload.get("action") or payload.get("command") or "status"
    if action == "status":
        return status()
    elif action == "version":
        return version()
    elif action == "list" or action == "list_skills":
        return list_skills()
    elif action == "find" or action == "search":
        return find_skills(payload.get("query", payload.get("keyword", "")))
    elif action == "add" or action == "install":
        return add_skill(payload.get("skill", payload.get("name", "")))
    else:
        args = payload.get("args") or action
        return run_cli_command(str(args))

if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description="RAVIX Agent Skills Bridge")
    parser.add_argument("--status", action="store_true")
    parser.add_argument("--version", action="store_true")
    parser.add_argument("--list", action="store_true")
    parser.add_argument("--find", type=str, help="Search for skills")
    parser.add_argument("--add", type=str, help="Add/install skill")
    args = parser.parse_args()

    if args.status:
        print(json.dumps(status(), indent=2))
    elif args.version:
        print(json.dumps(version(), indent=2))
    elif args.list:
        print(json.dumps(list_skills(), indent=2))
    elif args.find:
        print(json.dumps(find_skills(args.find), indent=2))
    elif args.add:
        print(json.dumps(add_skill(args.add), indent=2))
    else:
        print(json.dumps(status(), indent=2))
