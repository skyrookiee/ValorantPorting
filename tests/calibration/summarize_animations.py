r"""Summarize the pak animation inventory produced by the headless exporter.

Run from the repo after:
  dotnet run --project tests/export/GoldExport.csproj -c Release -- animinventory

It reads C:\Users\...\Temp\opencode\anim-inventory\inventory.json and prints the character/gun families and
how many weapon actions the production pairing rules resolve.
"""

import argparse
import json
from collections import Counter

WEAPONS = {
    "AK", "AutoPistol", "AutoShotgun", "BasePistol", "BattleRifle", "Boltsniper", "Burst", "Carbine", "Compact",
    "DMR", "Dmr", "Doublesniper", "Leversniper", "LMG", "Luger", "Melee", "Pistol", "PumpShotgun", "Shotgun",
    "SMG", "Sniper", "Vector",
}
ACTIONS = ["EquipFast", "Equip", "FireZoomed", "FireAdd", "Fire", "ReloadEmpty", "Reload", "InspectLoop",
           "InspectIn", "Inspect"]


def action(name):
    parts = name.split("_")
    for part in reversed(parts):
        if part in ACTIONS:
            return part
    return None


def weapon(name):
    return next((part for part in name.split("_") if part in WEAPONS), None)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--inventory", default=r"C:\Users\WH04M1\AppData\Local\Temp\opencode\anim-inventory\inventory.json")
    args = parser.parse_args()
    data = json.load(open(args.inventory, encoding="utf-8"))
    records = data["Records"]
    print("TOTAL", data["Total"])
    print("PREFIX", dict(Counter(r["Prefix"] for r in records).most_common()))

    for prefix in ("FP", "TP"):
        rows = [r for r in records if r["Prefix"].upper() == prefix
                and weapon(r["Name"]) and action(r["Name"])]
        paired = [r for r in rows if r["GunPair"]]
        print(f"\n{prefix}_ACTIONS {len(paired)}/{len(rows)}")
        print("  by_action", dict(Counter(action(r["Name"]) for r in rows)))
        print("  paired_by_action", dict(Counter(action(r["Name"]) for r in paired)))
        missing = Counter((weapon(r["Name"]), action(r["Name"])) for r in rows if not r["GunPair"])
        print("  missing_by_weapon_action", dict(missing.most_common(20)))

    # The GNTP family is the complete 3P gun set; print its actions/families.
    print("\nGNTP")
    for name in sorted(r["Name"] for r in records if r["Prefix"] == "GNTP" and "_Montage" not in r["Name"]):
        print(" ", name)


if __name__ == "__main__":
    main()
