"""Roguelancer ASSET2 - source asset discovery, hashing and duplicate detection.

Walks a read-only source collection (default: D:/dev/roguelancer/NEWASSETS),
records size/SHA-256/role for every file, lists the members of every archive
without extracting it, groups duplicate hashes, and writes:

  <out>/inventory.csv          one row per file
  <out>/archive_members.csv    one row per archive member
  <out>/duplicates.csv         one row per duplicate hash group
  <out>/inventory_summary.json totals

Hashes are cached in <out>/hash_cache.json keyed by (path, size, mtime), so a
re-run after new downloads only hashes new or changed files.

Usage: python -I asset_inventory.py [--source DIR] [--out DIR]
"""
import argparse
import csv
import hashlib
import json
import os
import subprocess
import sys
import zipfile
from collections import defaultdict

MODEL_EXT = {".fbx", ".glb", ".gltf", ".obj", ".blend", ".stl", ".dae", ".usdc", ".usd", ".max", ".3ds", ".c4d"}
TEXTURE_EXT = {".png", ".jpg", ".jpeg", ".tga", ".tif", ".tiff", ".exr", ".hdr", ".psd", ".webp", ".bmp", ".dds"}
ARCHIVE_EXT = {".zip", ".rar", ".7z"}
DOC_EXT = {".txt", ".md", ".docx", ".pdf", ".html"}
UNREAL_EXT = {".uasset", ".umap", ".uproject", ".ush", ".ini", ".runtime-xml", ".bin"}
TEMP_EXT = {".blend1", ".log", ".dmp", ".tmp", ".bak"}
SEVEN_ZIP = r"C:\Program Files\7-Zip\7z.exe"


def role_for(path):
    lower = path.lower().replace("\\", "/")
    ext = os.path.splitext(lower)[1]
    if ext in TEMP_EXT or "/saved/" in lower or "/intermediate/" in lower:
        return "temporary"
    if ext in UNREAL_EXT:
        return "unreal"
    if ext in MODEL_EXT:
        return "model"
    if ext in ARCHIVE_EXT:
        return "archive"
    if ext in TEXTURE_EXT:
        if "preview" in lower or "thumb" in lower or ext == ".webp":
            return "preview"
        return "texture"
    if ext in DOC_EXT or "license" in lower or "readme" in lower:
        return "document"
    return "other"


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 22), b""):
            h.update(chunk)
    return h.hexdigest()


def list_archive(path):
    ext = os.path.splitext(path)[1].lower()
    members = []
    try:
        if ext == ".zip":
            with zipfile.ZipFile(path) as z:
                for info in z.infolist():
                    if not info.is_dir():
                        members.append((info.filename, info.file_size, f"{info.CRC:08x}"))
            return members, "ok"
        if os.path.exists(SEVEN_ZIP):
            out = subprocess.run([SEVEN_ZIP, "l", "-slt", "-ba", path], capture_output=True, text=True, errors="replace", timeout=300)
            cur = {}
            for line in out.stdout.splitlines() + [""]:
                if not line.strip():
                    if cur.get("Path") and cur.get("Folder") != "+":
                        members.append((cur["Path"], int(cur.get("Size") or 0), cur.get("CRC", "")))
                    cur = {}
                    continue
                if " = " in line:
                    k, v = line.split(" = ", 1)
                    cur[k] = v
            return members, "ok" if out.returncode == 0 else f"7z exit {out.returncode}"
        return members, "no 7z"
    except Exception as exc:  # malformed archives are recorded, not fatal
        return members, f"error: {exc}"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", default=r"D:\dev\roguelancer\NEWASSETS")
    ap.add_argument("--out", default=r"E:\CodexArtifacts\Roguelancer\ASSET2\inventory")
    args = ap.parse_args()
    os.makedirs(args.out, exist_ok=True)
    cache_path = os.path.join(args.out, "hash_cache.json")
    cache = json.load(open(cache_path)) if os.path.exists(cache_path) else {}

    rows = []
    archive_rows = []
    for root, _dirs, files in os.walk(args.source):
        for name in sorted(files):
            full = os.path.join(root, name)
            rel = os.path.relpath(full, args.source)
            st = os.stat(full)
            key = f"{rel}|{st.st_size}|{int(st.st_mtime)}"
            digest = cache.get(key)
            if digest is None:
                digest = sha256(full)
                cache[key] = digest
            role = role_for(rel)
            top = rel.split(os.sep)[0]
            rows.append({"path": rel, "top_level": top, "ext": os.path.splitext(name)[1].lower(),
                         "role": role, "size": st.st_size, "sha256": digest})
            if role == "archive":
                members, status = list_archive(full)
                extracted_dir = os.path.join(args.source, os.path.splitext(name)[0]) if root == args.source else None
                for m, size, crc in members:
                    archive_rows.append({"archive": rel, "member": m, "size": size, "crc": crc,
                                         "role": role_for(m), "status": status,
                                         "already_extracted_alongside": bool(extracted_dir and os.path.isdir(extracted_dir))})
                if not members:
                    archive_rows.append({"archive": rel, "member": "", "size": 0, "crc": "", "role": "", "status": status,
                                         "already_extracted_alongside": False})
        json.dump(cache, open(cache_path, "w"))

    groups = defaultdict(list)
    for r in rows:
        groups[r["sha256"]].append(r)
    dup_rows = []
    for digest, members in groups.items():
        if len(members) > 1:
            dup_rows.append({"sha256": digest, "count": len(members), "size": members[0]["size"],
                             "paths": " | ".join(m["path"] for m in members)})
    for r in rows:
        r["duplicate_count"] = len(groups[r["sha256"]])

    def write(name, data, fields):
        with open(os.path.join(args.out, name), "w", newline="", encoding="utf-8") as f:
            w = csv.DictWriter(f, fieldnames=fields)
            w.writeheader()
            w.writerows(data)

    write("inventory.csv", rows, ["path", "top_level", "ext", "role", "size", "sha256", "duplicate_count"])
    write("archive_members.csv", archive_rows, ["archive", "member", "size", "crc", "role", "status", "already_extracted_alongside"])
    write("duplicates.csv", sorted(dup_rows, key=lambda d: -d["size"]), ["sha256", "count", "size", "paths"])
    by_role = defaultdict(lambda: [0, 0])
    for r in rows:
        by_role[r["role"]][0] += 1
        by_role[r["role"]][1] += r["size"]
    summary = {"source": args.source, "files": len(rows), "bytes": sum(r["size"] for r in rows),
               "unique_hashes": len(groups), "duplicate_groups": len(dup_rows),
               "duplicate_bytes_redundant": sum(d["size"] * (d["count"] - 1) for d in dup_rows),
               "archives": sum(1 for r in rows if r["role"] == "archive"), "archive_members": len(archive_rows),
               "by_role": {k: {"files": v[0], "bytes": v[1]} for k, v in sorted(by_role.items())}}
    json.dump(summary, open(os.path.join(args.out, "inventory_summary.json"), "w"), indent=2)
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    sys.exit(main())
