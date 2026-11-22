import subprocess
import json

cmd = ["powershell", "-NoProfile", "-Command", 
       "Get-CimInstance Win32_Process -Filter \"Name = 'brave.exe'\" | Select-Object ProcessId, CommandLine | ConvertTo-Json"]
try:
    res = subprocess.check_output(cmd).decode(errors="ignore")
    procs = json.loads(res)
    for p in procs:
        cmdline = p.get("CommandLine") or ""
        if "extension" in cmdline:
            print(f"PID: {p['ProcessId']}")
            print(f"  {cmdline}\n")
except Exception as e:
    print("Error:", e)
