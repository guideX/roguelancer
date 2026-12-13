"""Roguelancer ASSET2 - summarize inspect.json results and build contact sheets.

Usage: python -I summarize_inspections.py [--renders DIR]
Writes <renders>/inspection_summary.csv and <renders>/_sheets/<id>.jpg (all views of one asset in one strip).
"""
import argparse
import csv
import json
import os

from PIL import Image, ImageDraw


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--renders", default=r"E:\CodexArtifacts\Roguelancer\ASSET2\renders")
    a = ap.parse_args()
    sheets = os.path.join(a.renders, "_sheets")
    os.makedirs(sheets, exist_ok=True)
    rows = []
    for cid in sorted(os.listdir(a.renders)):
        d = os.path.join(a.renders, cid)
        ip = os.path.join(d, "inspect.json")
        if not os.path.isfile(ip):
            continue
        r = json.load(open(ip))
        c = json.load(open(os.path.join(d, "candidate.json"))) if os.path.exists(os.path.join(d, "candidate.json")) else {}
        dims = r.get("dimensions") or [0, 0, 0]
        rows.append({"id": cid, "import_ok": r.get("import_ok"), "tris": r.get("triangles"), "verts": r.get("vertices"),
                     "meshes": r.get("mesh_objects"), "materials": r.get("materials"),
                     "dims": "x".join(f"{v:.2f}" for v in dims), "mat_complete": round(r.get("material_completeness", 0), 2),
                     "missing_img": len(r.get("missing_images", [])), "repaired": len(r.get("repaired_images", [])),
                     "reconstructed": len(r.get("reconstructed_materials", [])), "no_uv": r.get("meshes_without_uv"),
                     "tex_sizes": " ".join(r.get("texture_sizes", [])), "size": c.get("size"), "sha256": c.get("sha256"),
                     "source": r.get("source"), "error": (r.get("error") or "")[:120]})
        views = [os.path.join(d, v) for v in r.get("renders", [])]
        if views:
            ims = [Image.open(v).convert("RGB").resize((256, 256)) for v in views]
            sheet = Image.new("RGB", (256 * len(ims), 276), (20, 20, 24))
            for i, im in enumerate(ims):
                sheet.paste(im, (i * 256, 20))
            ImageDraw.Draw(sheet).text((4, 4), f"{cid}  tris={r.get('triangles')}  dims={rows[-1]['dims']}", fill=(230, 230, 230))
            sheet.save(os.path.join(sheets, cid + ".jpg"), quality=85)
    with open(os.path.join(a.renders, "inspection_summary.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        w.writerows(rows)
    for r in rows:
        print(f"{r['id'][:60]:60} tris={r['tris']!s:>9} mats={r['materials']!s:>3} comp={r['mat_complete']} miss={r['missing_img']} rep={r['repaired']} rec={r['reconstructed']} dims={r['dims']} {r['error']}")


if __name__ == "__main__":
    main()
