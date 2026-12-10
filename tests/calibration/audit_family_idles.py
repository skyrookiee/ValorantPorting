r"""Audit every family idle scene in parallel (socket + barrel + view)."""
import concurrent.futures as futures
import json
import os
import subprocess
import sys

BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"
AUDIT = r"F:\ValorantPorting\tests\calibration\audit_scene.py"
MATRIX = r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix"
OUT = r"C:\Users\WH04M1\AppData\Local\Temp\opencode\family-idle-audit"
os.makedirs(OUT, exist_ok=True)

scenes = []
for name in sorted(os.listdir(MATRIX)):
    if not name.startswith("Family_") or "_anim_" in name:
        continue
    if name.endswith("_fp.json"):
        scenes.append((os.path.join(MATRIX, name), "fp"))
    elif name.endswith("_tp.json"):
        scenes.append((os.path.join(MATRIX, name), "tp"))

print(f"FAMILY_IDLE_SCENES {len(scenes)}", flush=True)


def run(item):
    scene, view = item
    stem = os.path.splitext(os.path.basename(scene))[0]
    out_json = os.path.join(OUT, stem + ".json")
    out_log = os.path.join(OUT, stem + ".log")
    args = [BLENDER, "-b", "--factory-startup", "--python", AUDIT, "--",
            "--scene", scene, "--view", view, "--scene-anim",
            "--left-report", "--right-report", "--min-barrel", "0.98",
            "--out", out_json]
    with open(out_log, "w", encoding="utf-8") as log:
        result = subprocess.run(args, stdout=log, stderr=subprocess.STDOUT)
    return stem, result.returncode, out_json


results = []
with futures.ThreadPoolExecutor(max_workers=4) as pool:
    for stem, code, out_json in pool.map(run, scenes):
        print(f"FAMILY_IDLE {stem} exit={code}", flush=True)
        results.append((stem, code, out_json))

rows = []
for stem, code, path in results:
    row = {"scene": stem, "exit": code, "passed": False}
    if os.path.exists(path):
        try:
            data = json.load(open(path, encoding="utf-8"))
            row["passed"] = bool(data.get("passed"))
            row["view"] = data.get("view")
            row["barrel"] = data["records"][0]["barrel_dot_forward"]
            row["left_m"] = data["records"][0]["gun_left_target_m"]
            row["finger_m"] = data["records"][0]["gun_trigger_to_finger_m"]
        except Exception as error:
            row["error"] = str(error)
    rows.append(row)

summary = {
    "total": len(rows),
    "passed": sum(1 for r in rows if r["passed"]),
    "failed": sum(1 for r in rows if not r["passed"]),
    "scenes": rows,
}
path = os.path.join(OUT, "family-idle-summary.json")
json.dump(summary, open(path, "w", encoding="utf-8"), indent=2)
print("FAMILY_IDLE_SUMMARY", json.dumps({k: v for k, v in summary.items() if k != "scenes"}), flush=True)
for row in rows:
    if not row["passed"]:
        print("FAMILY_IDLE_FAIL", json.dumps(row), flush=True)
sys.exit(0 if summary["failed"] == 0 else 1)
