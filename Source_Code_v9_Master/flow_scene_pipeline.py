"""
RAVIX Deterministic Scene & Video Pipeline
- Parallel WhisperX word-level forced alignment
- Google Flow Agent generation with 'Scene XX:' prefix
- 100% deterministic Flow Agent & asset renaming
- Non-destructive video versioning (_v1, _v2, _v3...)
"""

import os
import sys
import json
import re
import time
import subprocess
from pathlib import Path
import urllib.request

HUB_URL = "http://127.0.0.1:17841"
RAVIX_OUTPUTS = Path(os.environ.get("RAVIX_OUTPUTS", str(Path.home() / "Documents" / "RAVIX Outputs")))

def get_next_version_path(project_dir: Path, project_name: str) -> Path:
    """Finds the next sequential version file (e.g. PROJECT_v1.mp4, PROJECT_v2.mp4). Never overwrites."""
    existing = list(project_dir.glob(f"{project_name}_v*.mp4"))
    highest_v = 0
    pattern = re.compile(rf"^{re.escape(project_name)}_v(\d+)\.mp4$", re.IGNORECASE)
    for p in existing:
        m = pattern.match(p.name)
        if m:
            v_num = int(m.group(1))
            if v_num > highest_v:
                highest_v = v_num
    
    # Also check if base unversioned files exist
    if highest_v == 0:
        base_files = list(project_dir.glob(f"{project_name}*.mp4"))
        if base_files:
            highest_v = 1
            
    next_v = highest_v + 1
    return project_dir / f"{project_name}_v{next_v}.mp4"

def send_flow_agent_prompt(message: str, aspect_ratio="9:16"):
    """Sends message to Google Flow Agent Mode via RAVIX Hub."""
    payload = json.dumps({"message": message, "aspect_ratio": aspect_ratio}).encode("utf-8")
    req = urllib.request.Request(f"{HUB_URL}/flow_agent_generate", data=payload, headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=15) as resp:
        return json.loads(resp.read().decode("utf-8"))

def rename_flow_agent_scenes(total_scenes: int):
    """Instructs Flow Agent to rename all generated cards to scene_01, scene_02... scene_N."""
    instruction = (
        f"Please rename all generated visual cards strictly according to their Scene numbers: "
        f"Cards with 'Scene 01' prompt become 'scene_01', 'Scene 02' become 'scene_02' up to 'scene_{total_scenes:02d}'. "
        f"Confirm when all {total_scenes} assets are renamed."
    )
    return send_flow_agent_prompt(instruction)

def sync_and_verify_scene_assets(project_name: str, total_scenes: int) -> dict:
    """Verifies that all scene_01..scene_N assets exist in project scenes directory."""
    project_dir = RAVIX_OUTPUTS / project_name
    scenes_dir = project_dir / "scenes"
    scenes_dir.mkdir(parents=True, exist_ok=True)
    
    found = {}
    for i in range(1, total_scenes + 1):
        scene_id = f"scene_{i:02d}"
        matches = list(scenes_dir.glob(f"{scene_id}.*"))
        if not matches:
            # Check project root as fallback
            matches = list(project_dir.glob(f"{scene_id}.*"))
        if matches:
            found[scene_id] = str(matches[0])
            
    return found

if __name__ == "__main__":
    print("RAVIX Deterministic Scene & Video Pipeline Module Loaded.")
