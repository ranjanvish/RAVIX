import subprocess
import json
import time
import os

cmd = ["powershell", "-NoProfile", "-Command",
       "Get-CimInstance Win32_Process -Filter \"Name = 'brave.exe'\" | Select-Object ProcessId, CommandLine | ConvertTo-Json"]
procs = json.loads(subprocess.check_output(cmd).decode(errors="ignore"))
pids = [p["ProcessId"] for p in procs if "--extension-process" in (p.get("CommandLine") or "")]
print("Terminating extension pids to force clean reload from disk:", pids)
for pid in pids:
    os.system(f"taskkill /F /PID {pid} >nul 2>&1")

print("Waiting 4s for extensions to auto-restart with new code...")
time.sleep(4)
print("Done!")
