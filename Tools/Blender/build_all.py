"""Rebuilds every finished asset, validates it and renders the previews.
Needs RTS_ART_CACHE with the CC0 sources from docs/art/CREDITS.md (tex/<Id>/..., hdri/...).
sh b.sh build_all.py -- [asset ...]"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bake, validate, importlib

ASSETS = ["frigate", "artillery", "turret_laser", "turret_flak", "turret_missile", "conqueror", "support", "fighter", "scout",
          "station_t1", "station_t2", "station_t3", "fighter_b", "frigate_b",
          "artillery_b", "scout_b", "support_b", "conqueror_b"]            # about five minutes each, stations ten

if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ok = True
    for m in a or ASSETS:
        bake.run(m)
        ok &= validate.check(importlib.import_module(m).NAME)
    sys.exit(0 if ok else 1)
