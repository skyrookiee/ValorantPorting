r"""Run the base export validation over all skins in four parallel processes and combine the results."""
import json
import os
import subprocess
import sys

DOTNET = ["dotnet", "run", "--project", r"F:\ValorantPorting\tests\export\GoldExport.csproj",
          "-c", "Release", "--no-build", "--", "exportaudit", "base"]
OUT = r"C:\Users\WH04M1\AppData\Local\Temp\opencode\exportaudit-base-parts"
os.makedirs(OUT, exist_ok=True)
ranges = [(0, 360), (360, 720), (720, 1080), (1080, 1500)]

procs = []
for start, end in ranges:
    log = os.path.join(OUT, f"part-{start}-{end}.log")
    handle = open(log, "w", encoding="utf-8")
    proc = subprocess.Popen(DOTNET + [f"{start}:{end}"], stdout=handle, stderr=subprocess.STDOUT)
    procs.append((start, end, proc, handle, log))
    print(f"START {start}:{end} pid={proc.pid}", flush=True)

failed = []
for start, end, proc, handle, log in procs:
    code = proc.wait()
    handle.close()
    print(f"DONE {start}:{end} exit={code}", flush=True)
    text = open(log, encoding="utf-8", errors="replace").read()
    for line in text.splitlines():
        if line.startswith("EXPORTAUDIT_FAIL") or line.startswith("EXPORTAUDIT_TOTAL"):
            print(f"[{start}:{end}] {line}", flush=True)
    if code != 0:
        failed.append((start, end, code))

print("EXPORTAUDIT_PARTS_DONE", json.dumps({"parts": len(ranges), "failed_parts": failed}), flush=True)
sys.exit(0 if not failed else 1)
