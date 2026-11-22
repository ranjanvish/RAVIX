"""
Self-healing RAVIX Hub launcher and health check.
Ensures port 17841 is listening and responsive.
"""

import os
import time
import subprocess
import urllib.request
import json
from pathlib import Path

EXE_PATH = Path(os.environ.get("RAVIX_EXE", str(Path(__file__).resolve().parent / "RAVIX.exe")))

def is_hub_healthy() -> bool:
    try:
        with urllib.request.urlopen("http://127.0.0.1:17841/status", timeout=3) as resp:
            data = json.loads(resp.read().decode("utf-8"))
            return data.get("ok") is True and data.get("ready") is True
    except Exception:
        return False

def ensure_hub():
    if is_hub_healthy():
        return True
    
    print("RAVIX Hub is offline. Launching RAVIX.exe...")
    try:
        subprocess.Popen(
            [str(EXE_PATH), "--daemon"],
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
            cwd=str(EXE_PATH.parent)
        )
    except FileNotFoundError:
        print(f"Error: RAVIX.exe not found at {EXE_PATH}")
        return False
    
    # Exponential backoff: wait longer as startup progresses
    for attempt in range(30):
        wait = min(0.5 * (1.3 ** min(attempt, 10)), 3.0)
        time.sleep(wait)
        if is_hub_healthy():
            print(f"RAVIX Hub is now online and healthy (attempt {attempt+1}).")
            return True
            
    print("Warning: RAVIX Hub did not become healthy within startup timeout.")
    return False

if __name__ == "__main__":
    ok = ensure_hub()
    print("Status:", "OK" if ok else "FAILED")
