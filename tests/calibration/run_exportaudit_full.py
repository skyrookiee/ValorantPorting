r"""Run the full level/chroma export validation over every skin in parallel parts."""
import json
import os
import subprocess
import sys

DOTNET = ["dotnet", "run", "--project", r"F:\ValorantPorting\tests\export\GoldExport.csproj",
          "-c", "Release", "--no-build", "--", "exportaudit"]
OUT = r"C:\Users\WH04M1\AppData\Local\Temp\opencode\exportaudit-full-parts"
os.makedirs(OUT, exist_ok=True)
# 1,443 skins split into 8 ranges of ~181
ranges = [(start, min(1500, start + 181)) for start in range(0, 1443, 181)]

procs = []
for start, end in ranges:
    log = os.path.join(OUT, f"part-{start}-{end}.log")
    handle = open(log, "w", encoding="utf-8")
    proc = subprocess.Popen(DOTNET + [f"{start}:{end}"], stdout=handle, stderr=subprocess.STDOUT)
    procs.append((start, end, proc, handle, log))
    print(f"START {start}:{end} pid={proc.pid}", flush=True)

failed = []
totals = []
for start, end, proc, handle, log in procs:
    code = proc.wait()
    handle.close()
    text = open(log, encoding="utf-8", errors="replace").read()
    total = [line for line in text.splitlines() if line.startswith("EXPORTAUDIT_TOTAL")]
    failures = [line for line in text.splitlines() if line.startswith("EXPORTAUDIT_FAIL")]
    totals.extend(total)
    print(f"DONE {start}:{end} exit={code} {total[-1] if total else 'no-total'}", flush=True)
    for line in failures:
        print(f"[{start}:{end}] {line}", flush=True)
    if code != 0:
        failed.append((start, end, code, len(failures)))

summary = {"parts": len(ranges), "failed_parts": failed, "totals": totals}
print("EXPORTAUDIT_FULL_DONE " + json.dumps(summary), flush=True)
sys.exit(0 if not failed else 1)
