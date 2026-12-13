"""Roguelancer ASSET2 - prepare equirectangular space panoramas for SpaceSkybox.

The downloaded panoramas are 360-degree equirectangular renders stored at 3840x2160
(16:9). SpaceSkybox expects a 2:1 equirectangular texture, so each is resampled to
<width>x<width/2>, the horizontal wrap seam is cross-faded over a few columns, and
the result is written with seam/brightness metrics.

Usage: python -I convert_skybox.py --source IMG --id ID [--width 4096] [--library DIR] [--gain 1.0]
"""
import argparse
import hashlib
import json
import os

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for c in iter(lambda: f.read(1 << 22), b""):
            h.update(c)
    return h.hexdigest()


def seam_metrics(a):
    return {"seam_mean_abs": float(np.abs(a[:, 0] - a[:, -1]).mean()),
            "adjacent_mean_abs": float(np.abs(a[:, 1] - a[:, 2]).mean())}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", required=True)
    ap.add_argument("--id", required=True)
    ap.add_argument("--width", type=int, default=4096)
    ap.add_argument("--gain", type=float, default=1.0)
    ap.add_argument("--blend", type=int, default=24, help="columns cross-faded across the wrap seam")
    ap.add_argument("--library", default=r"E:\CodexArtifacts\Roguelancer\ASSET2\library")
    a = ap.parse_args()
    out = os.path.join(a.library, "Environments", "Skyboxes", a.id)
    os.makedirs(out, exist_ok=True)
    src = Image.open(a.source).convert("RGB")
    before = seam_metrics(np.asarray(src).astype(np.float32))
    w, h = a.width, a.width // 2
    img = np.asarray(src.resize((w, h), Image.LANCZOS)).astype(np.float32)
    n = a.blend
    if n > 0:
        # cross-fade the last/first n columns toward their wrapped average so u=0 and u=1 meet
        left = img[:, :n].copy()
        right = img[:, -n:].copy()
        for i in range(n):
            t = 0.5 * (1 - i / n)  # 0.5 at the seam, 0 at n columns in
            img[:, i] = left[:, i] * (1 - t) + right[:, n - 1 - i] * t
            img[:, w - 1 - i] = right[:, n - 1 - i] * (1 - t) + left[:, i] * t
    img = np.clip(img * a.gain, 0, 255).astype(np.uint8)
    after = seam_metrics(img.astype(np.float32))
    dst = os.path.join(out, a.id + ".png")
    Image.fromarray(img).save(dst, optimize=True)
    Image.fromarray(img).resize((1024, 512), Image.LANCZOS).save(os.path.join(out, "preview.jpg"), quality=88)
    rep = {"id": a.id, "source": a.source, "source_sha256": sha256(a.source), "source_size": list(src.size),
           "output": os.path.basename(dst), "output_size": [w, h], "output_sha256": sha256(dst),
           "output_bytes": os.path.getsize(dst), "source_bytes": os.path.getsize(a.source),
           "gain": a.gain, "seam_blend_columns": n, "seam_before": before, "seam_after": after,
           "mean_luma": float(img.mean()), "ok": True,
           "notes": "16:9 UHD equirectangular render resampled to 2:1; poles pinch as in any equirect source."}
    json.dump(rep, open(os.path.join(out, "convert.json"), "w"), indent=2)
    print(json.dumps({k: rep[k] for k in ("id", "output_size", "seam_before", "seam_after", "mean_luma")}))


if __name__ == "__main__":
    main()
