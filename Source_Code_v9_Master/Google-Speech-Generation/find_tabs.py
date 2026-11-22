import subprocess
import json

cmd = ["powershell", "-NoProfile", "-Command",
       "Get-CimInstance Win32_Process -Filter \"Name = 'brave.exe'\" | Select-Object ProcessId, CommandLine | ConvertTo-Json"]
res = subprocess.check_output(cmd).decode(errors="ignore")
procs = json.loads(res)
renderers = [p["ProcessId"] for p in procs if "--type=renderer" in (p.get("CommandLine") or "") and "--extension-process" not in (p.get("CommandLine") or "")]
print("Tab Renderer PIDs (not extensions):", renderers)
