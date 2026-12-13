"""Roguelancer ASSET2 - run blender_convert.py for every entry in asset_specs.json, incrementally.

An entry is skipped when its library folder already holds a successful convert.json
produced from the same spec and the same source SHA-256 (use --force to redo).

Usage: python -I batch_convert.py [--specs asset_specs.json] [--library DIR] [--only SUBSTR] [--jobs 3] [--force]
"""
import argparse
import concurrent.futures as cf
import hashlib
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.1\blender.exe"
NEW = r"D:\dev\roguelancer\NEWASSETS"
EXTRACT = r"E:\CodexArtifacts\Roguelancer\ASSET2\extract"


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for c in iter(lambda: f.read(1 << 22), b""):
            h.update(c)
    return h.hexdigest()


def resolve(p):
    return p.replace("$NEW", NEW).replace("$EXTRACT", EXTRACT)


def run(entry, library, force):
    spec = {k: (resolve(v) if isinstance(v, str) else [resolve(x) for x in v] if k == "search" else v) for k, v in entry.items()}
    out = os.path.join(library, spec["category"], spec["id"])
    spec["out"] = out
    os.makedirs(out, exist_ok=True)
    spec_key = hashlib.sha256(json.dumps(entry, sort_keys=True).encode()).hexdigest()
    src_hash = sha256(spec["source"])
    cj = os.path.join(out, "convert.json")
    if not force and os.path.exists(cj):
        prev = json.load(open(cj))
        if prev.get("ok") and prev.get("spec_key") == spec_key and prev.get("source_sha256") == src_hash:
            return spec["id"], "cached"
    sp = os.path.join(out, "spec.json")
    json.dump(spec, open(sp, "w"), indent=2)
    cmd = [BLENDER, "--background", "--factory-startup", "--disable-autoexec", "--python",
           os.path.join(HERE, "blender_convert.py"), "--", "--spec", sp]
    try:
        p = subprocess.run(cmd, capture_output=True, text=True, errors="replace", timeout=3600)
        open(os.path.join(out, "convert.log"), "w", encoding="utf-8").write(p.stdout[-300000:] + "\n--stderr--\n" + p.stderr[-50000:])
    except subprocess.TimeoutExpired:
        return spec["id"], "timeout"
    if os.path.exists(cj):
        r = json.load(open(cj))
        r["spec_key"] = spec_key
        json.dump(r, open(cj, "w"), indent=2)
        return spec["id"], ("ok %s tris %s" % (r.get("triangles"), r.get("error", ""))) if r.get("ok") else "failed " + r.get("error", "")[:200]
    return spec["id"], "failed (no convert.json)"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--specs", default=os.path.join(HERE, "asset_specs.json"))
    ap.add_argument("--library", default=r"E:\CodexArtifacts\Roguelancer\ASSET2\library")
    ap.add_argument("--only")
    ap.add_argument("--jobs", type=int, default=3)
    ap.add_argument("--force", action="store_true")
    a = ap.parse_args()
    specs = json.load(open(a.specs))["assets"]
    if a.only:
        specs = [s for s in specs if any(o in s["id"] for o in a.only.split(","))]
    with cf.ThreadPoolExecutor(a.jobs) as ex:
        for cid, st in ex.map(lambda s: run(s, a.library, a.force), specs):
            print(cid, st, flush=True)


if __name__ == "__main__":
    sys.exit(main())
