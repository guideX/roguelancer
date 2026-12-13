"""Roguelancer ASSET2 - discover model candidates and run blender_inspect.py on each, incrementally.

Candidate discovery prefers one importable format per asset stem
(fbx > glb > gltf > blend > obj > dae > stl > usdc); alternates are recorded,
not re-rendered. Results are keyed by the source SHA-256, so a model that was
already inspected is skipped unless --force is given.

Usage: python -I batch_inspect.py [--roots DIR ...] [--out DIR] [--jobs 4] [--only SUBSTR] [--force]
"""
import argparse
import concurrent.futures as cf
import hashlib
import json
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.1\blender.exe"
PREF = [".fbx", ".glb", ".gltf", ".blend", ".obj", ".dae", ".stl", ".usdc"]
SKIP_EXT = {".max", ".c4d", ".3ds", ".blend1"}


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 22), b""):
            h.update(chunk)
    return h.hexdigest()


def slug(s):
    return re.sub(r"[^a-z0-9]+", "_", s.lower()).strip("_")[:80]


def discover(roots):
    groups = {}
    for root in roots:
        for d, _ds, files in os.walk(root):
            low = d.lower()
            if "\\saved\\" in low or "\\intermediate\\" in low:
                continue
            for f in files:
                ext = os.path.splitext(f)[1].lower()
                if ext not in PREF:
                    continue
                full = os.path.join(d, f)
                stem = os.path.splitext(f)[0].lower()
                key = (d.lower(), stem)
                groups.setdefault(key, []).append(full)
    cands = []
    for (_d, _stem), files in groups.items():
        files.sort(key=lambda p: PREF.index(os.path.splitext(p)[1].lower()))
        primary = files[0]
        rel = None
        for root in roots:
            if primary.lower().startswith(root.lower()):
                rel = os.path.relpath(primary, root)
                rel_root = root
        cands.append({"id": slug(rel), "source": primary, "rel": rel, "root": rel_root, "alternates": files[1:]})
    # the USD export of EndlessJourney is an alternate of its FBX
    return sorted(cands, key=lambda c: c["id"])


def run_one(c, out_root, force):
    out = os.path.join(out_root, c["id"])
    os.makedirs(out, exist_ok=True)
    meta_path = os.path.join(out, "candidate.json")
    digest = sha256(c["source"])
    c["sha256"] = digest
    c["size"] = os.path.getsize(c["source"])
    prev = json.load(open(meta_path)) if os.path.exists(meta_path) else None
    if not force and prev and prev.get("sha256") == digest and os.path.exists(os.path.join(out, "inspect.json")):
        return c["id"], "cached"
    top = os.path.join(c["root"], c["rel"].split(os.sep)[0])
    search = [top if os.path.isdir(top) else os.path.dirname(c["source"])]
    # loose-file assets (e.g. scifi+garage.fbx) keep textures in shared folders next to them
    if not os.path.isdir(top):
        for extra in ("Textures", "Textures(1)", "TEXTURE"):
            p = os.path.join(c["root"], extra)
            if os.path.isdir(p):
                search.append(p)
    cmd = [BLENDER, "--background", "--factory-startup", "--disable-autoexec", "--python",
           os.path.join(HERE, "blender_inspect.py"), "--", "--source", c["source"], "--out", out, "--views", "6", "--size", "512"]
    for s in search:
        cmd += ["--search", s]
    try:
        p = subprocess.run(cmd, capture_output=True, text=True, errors="replace", timeout=1200)
        open(os.path.join(out, "blender.log"), "w", encoding="utf-8").write(p.stdout[-200000:] + "\n--stderr--\n" + p.stderr[-50000:])
        status = "ok" if "ASSET2_INSPECT_DONE True" in p.stdout else "failed"
    except subprocess.TimeoutExpired:
        status = "timeout"
    c["status"] = status
    json.dump(c, open(meta_path, "w"), indent=2)
    return c["id"], status


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--roots", nargs="+", default=[r"D:\dev\roguelancer\NEWASSETS", r"E:\CodexArtifacts\Roguelancer\ASSET2\extract"])
    ap.add_argument("--out", default=r"E:\CodexArtifacts\Roguelancer\ASSET2\renders")
    ap.add_argument("--jobs", type=int, default=4)
    ap.add_argument("--only")
    ap.add_argument("--force", action="store_true")
    a = ap.parse_args()
    cands = discover(a.roots)
    if a.only:
        cands = [c for c in cands if a.only.lower() in c["id"]]
    json.dump(cands, open(os.path.join(a.out, "candidates.json"), "w"), indent=2)
    print(f"{len(cands)} candidates")
    with cf.ThreadPoolExecutor(a.jobs) as ex:
        for cid, st in ex.map(lambda c: run_one(c, a.out, a.force), cands):
            print(st, cid, flush=True)


if __name__ == "__main__":
    sys.exit(main())
