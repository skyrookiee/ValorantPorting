r"""Summarize a matrix audit folder (output of audit_scene.py --out ...)."""

import argparse
import glob
import json
import os


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--folder", required=True)
    args = parser.parse_args()
    rows = []
    for path in sorted(glob.glob(os.path.join(args.folder, "*.json"))):
        try:
            data = json.load(open(path, encoding="utf-8"))
        except Exception:
            continue
        records = data.get("records") or []
        first = records[0] if records else {}
        last = records[-1] if records else {}
        motion = data.get("gun_motion_m") or {}
        rows.append({
            "scene": os.path.splitext(os.path.basename(path))[0],
            "passed": data.get("passed"),
            "view": data.get("view"),
            "agent": data.get("agent"),
            "gun": data.get("gun"),
            "gun_action": (data.get("actions") or [{}])[0].get("gun_action") if data.get("actions") else None,
            "frames": (data.get("actions") or [{}])[0].get("arm_frames") if data.get("actions") else [first.get("frame"), last.get("frame")],
            "barrel_start": first.get("barrel_dot_forward"),
            "barrel_end": last.get("barrel_dot_forward"),
            "left_m": last.get("gun_left_target_m"),
            "trigger_mesh_m": last.get("max_trigger_mesh_m") or (data.get("actions") or [{}])[0].get("max_trigger_mesh_m"),
            "gun_motion": {k: round(v, 4) for k, v in motion.items() if v > 0.001},
        })
    for row in rows:
        print(json.dumps(row, default=str))
    passed = sum(1 for row in rows if row["passed"])
    print(f"SUMMARY {passed}/{len(rows)} passed")


if __name__ == "__main__":
    main()
