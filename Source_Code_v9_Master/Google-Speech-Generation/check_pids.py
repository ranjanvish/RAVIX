import subprocess
import json

cmd = ["powershell", "-NoProfile", "-Command",
       "Get-CimInstance Win32_Process -Filter \"Name = 'brave.exe'\" | Select-Object ProcessId, CommandLine | ConvertTo-Json"]
res = subprocess.check_output(cmd).decode(errors="ignore")
procs = json.loads(res)
ext_pids = [p["ProcessId"] for p in procs if "--extension-process" in (p.get("CommandLine") or "")]
print("Extension process PIDs:", ext_pids)
