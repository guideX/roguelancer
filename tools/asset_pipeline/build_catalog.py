"""Roguelancer ASSET2 - build the self-contained visual asset catalog (HTML + copied images).

Inputs: inventory summary, Blender inspections, conversion results (library), in-game
showcase capture results, licensing.json and curation.json (editorial verdicts).
Output: <artifacts>/catalog/index.html with images under catalog/img (relative links only).

Usage: python -I build_catalog.py [--artifacts DIR]
"""
import argparse
import csv
import html
import json
import os
import shutil

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))

SECTIONS = [
    ("recommended", "Recommended for immediate integration", "Converted, runtime-qualified in Roguelancer, and the strongest fit for the campaign or space sim. Licence status is shown per asset: only 'verified' assets are in the public repository."),
    ("available", "Converted and available for future use", "Converted and runtime-qualified; useful but not first picks."),
    ("repair", "Requires further repair", "Imports, but materials, scale or geometry need more work before use."),
    ("rejected", "Rejected or unsuitable", "Third-party franchise/brand designs, blockouts, scene junk, or formats that could not be converted here."),
]
SHIP_GROUPS = [
    ("escape_ship_candidate", "Adam's escape ship candidates"),
    ("pirate_transport_candidate", "Adam's permanent pirate transport candidates"),
    ("civilian_traffic", "Civilian traffic"),
    ("police_fighter", "Military and police ships"),
    ("capital_ship", "Capital ships"),
    ("industrial_tug", "Industrial vessels"),
]


def thumb(src, dst, size):
    if not os.path.exists(src):
        return False
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    if not os.path.exists(dst) or os.path.getmtime(dst) < os.path.getmtime(src):
        im = Image.open(src).convert("RGB")
        im.thumbnail(size)
        im.save(dst, quality=84)
    return True


def esc(s):
    return html.escape(str(s if s is not None else ""))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--artifacts", default=r"E:\CodexArtifacts\Roguelancer\ASSET2")
    a = ap.parse_args()
    root = a.artifacts
    cat_dir = os.path.join(root, "catalog")
    img_dir = os.path.join(cat_dir, "img")
    os.makedirs(img_dir, exist_ok=True)
    specs = {s["id"]: s for s in json.load(open(os.path.join(HERE, "asset_specs.json")))["assets"]}
    lic = json.load(open(os.path.join(HERE, "licensing.json")))
    cur = json.load(open(os.path.join(HERE, "curation.json")))
    inv = json.load(open(os.path.join(root, "inventory", "inventory_summary.json")))
    show_path = os.path.join(root, "showcase", "showcase_results.json")
    show = {r["id"]: r for r in json.load(open(show_path))} if os.path.exists(show_path) else {}
    inspections = list(csv.DictReader(open(os.path.join(root, "renders", "inspection_summary.csv"), encoding="utf-8")))

    def collection_of(src):
        s = src.replace("$NEW\\", "").replace("$EXTRACT\\", "")
        for k in lic["collections"]:
            if s.startswith(k) or s.replace("_", "+").startswith(k) or k.replace("+", "_").replace(" ", "_") in s.replace(" ", "_"):
                return k
        return s.split("\\")[0]

    cards = {k: [] for k, _, _ in SECTIONS}
    ship_cards = {k: [] for k, _ in SHIP_GROUPS}
    totals = {"converted": 0, "runtime_ok": 0, "source_bytes": 0, "runtime_bytes": 0}
    seen_sources = set()
    for sid, spec in specs.items():
        if spec["category"] == "Calibration":
            continue
        conv_dir = os.path.join(root, "library", spec["category"], sid)
        cj = os.path.join(conv_dir, "convert.json")
        conv = json.load(open(cj)) if os.path.exists(cj) else {}
        sh = show.get(sid, {})
        verdict = cur.get("assets", {}).get(sid, {})
        tier = verdict.get("tier") or ("available" if conv.get("ok") and sh.get("loaded") else "repair")
        coll = collection_of(spec["source"])
        lc = lic["collections"].get(coll, {"class": "pending", "evidence": "not classified"})
        if conv.get("ok"):
            totals["converted"] += 1
            totals["runtime_bytes"] += conv.get("runtime_bytes", 0)
            if conv.get("source_sha256") not in seen_sources:
                seen_sources.add(conv.get("source_sha256"))
                totals["source_bytes"] += conv.get("source_bytes", 0)
        if sh.get("loaded"):
            totals["runtime_ok"] += 1
        imgs = []
        if thumb(os.path.join(conv_dir, "view_three_quarter.png"), os.path.join(img_dir, sid + "_blender.jpg"), (320, 320)):
            imgs.append(("Blender (converted)", "img/" + sid + "_blender.jpg"))
        for v in ("three_quarter", "side"):
            src = os.path.join(root, "showcase", f"{sid}_{v}.png")
            if thumb(src, os.path.join(img_dir, f"{sid}_game_{v}.jpg"), (480, 270)):
                imgs.append((f"In game: {v.replace('_', ' ')}", f"img/{sid}_game_{v}.jpg"))
        dims = conv.get("dimensions_m") or []
        meta = [
            ("Source", spec["source"].replace("$NEW\\", "NEWASSETS\\").replace("$EXTRACT\\", "extract\\")),
            ("Source SHA-256", (conv.get("source_sha256") or "")[:16] + "..."),
            ("Collection licence", f"{lc['class']}: {lc['evidence']}"),
            ("Triangles", f"{conv.get('source_triangles', '?')} -> {conv.get('triangles', '?')}"),
            ("Materials textured", f"{round(conv.get('material_completeness', 0) * 100)}%" if conv else "-"),
            ("Size (m)", " x ".join(f"{d:.2f}" for d in dims) if dims else "-"),
            ("Runtime package", f"{conv.get('runtime_bytes', 0) / 1e6:.2f} MB" if conv else "-"),
            ("Game load", ("OK" if sh.get("loaded") else ("FAILED: " + str(sh.get("error")) if sh else "not run")) +
             (f", {sh.get('parts')} parts, {sh.get('textured_parts')} textured, {sh.get('load_ms')} ms" if sh.get("loaded") else "")),
            ("Roles", ", ".join(spec.get("roles", []))),
            ("Library", os.path.relpath(conv_dir, cat_dir).replace("\\", "/")),
        ]
        card = {"id": sid, "name": spec.get("display_name", sid), "tier": tier, "licence": lc["class"],
                "verdict": verdict.get("note", ""), "imgs": imgs, "meta": meta, "content_root": spec.get("content_root", "local")}
        cards[tier].append(card)
        for role, _ in SHIP_GROUPS:
            if role in spec.get("roles", []) or (role == "police_fighter" and ("military" in spec.get("roles", []) or "military_fighter" in spec.get("roles", []))) \
                    or (role == "industrial_tug" and any(r.startswith("industrial") or r == "mining" for r in spec.get("roles", []))) \
                    or (role == "capital_ship" and "battleship" in spec.get("roles", [])):
                ship_cards[role].append(card)

    for item in cur.get("rejected_sources", []):
        rid = item["id"]
        insp = next((r for r in inspections if r["id"] == item.get("inspection")), None)
        imgs = []
        if insp and thumb(os.path.join(root, "renders", insp["id"], "view_three_quarter.png"), os.path.join(img_dir, rid + "_insp.jpg"), (320, 320)):
            imgs.append(("Blender inspection", "img/" + rid + "_insp.jpg"))
        cards["rejected"].append({"id": rid, "name": item["name"], "tier": "rejected", "licence": item.get("licence", ""),
                                  "verdict": item["reason"], "imgs": imgs, "content_root": "-",
                                  "meta": [("Source", item.get("source", "")), ("Triangles", insp["tris"] if insp else "-")]})

    sky_cards = []
    sky_dir = os.path.join(root, "library", "Environments", "Skyboxes")
    if os.path.isdir(sky_dir):
        for sid in sorted(os.listdir(sky_dir)):
            r = json.load(open(os.path.join(sky_dir, sid, "convert.json")))
            imgs = []
            if thumb(os.path.join(sky_dir, sid, "preview.jpg"), os.path.join(img_dir, sid + "_pano.jpg"), (640, 320)):
                imgs.append(("Equirect (2:1)", "img/" + sid + "_pano.jpg"))
            for v in ("seam_minus_z", "up"):
                if thumb(os.path.join(root, "showcase", f"{sid}_{v}.png"), os.path.join(img_dir, f"{sid}_{v}.jpg"), (480, 270)):
                    imgs.append(("In game: " + v.replace("_", " "), f"img/{sid}_{v}.jpg"))
            sh = show.get(sid, {})
            sky_cards.append({"id": sid, "name": sid, "tier": "", "licence": "pending", "verdict": cur.get("skyboxes", {}).get(sid, ""), "imgs": imgs, "content_root": "local",
                              "meta": [("Source", r["source"]), ("Resolution", f"{r['source_size']} -> {r['output_size']}"),
                                       ("Seam |u0-u1|", f"{r['seam_before']['seam_mean_abs']:.2f} -> {r['seam_after']['seam_mean_abs']:.2f}"),
                                       ("Game load", ("OK " + str(sh.get("texture"))) if sh.get("loaded") else "not run")]})

    def render_card(c):
        badge = {"verified": "ok", "attribution": "warn", "project_owned": "ok"}.get(c["licence"], "bad" if c["licence"] == "unsuitable" else "warn")
        imgs = "".join(f'<figure><a href="{esc(src)}"><img loading="lazy" src="{esc(src)}" alt="{esc(cap)}"></a><figcaption>{esc(cap)}</figcaption></figure>' for cap, src in c["imgs"])
        rows = "".join(f"<tr><th>{esc(k)}</th><td>{esc(v)}</td></tr>" for k, v in c["meta"])
        root_note = '<span class="pill ok">in repository</span>' if c["content_root"] == "game" else ('<span class="pill">local evaluation</span>' if c["content_root"] == "local" else "")
        return f'''<article class="card" id="{esc(c['id'])}"><header><h3>{esc(c['name'])}</h3><code>{esc(c['id'])}</code>
<span class="pill {badge}">licence: {esc(c['licence'])}</span>{root_note}</header>
<div class="imgs">{imgs}</div>{f'<p class="verdict">{esc(c["verdict"])}</p>' if c["verdict"] else ''}<table>{rows}</table></article>'''

    parts = []
    parts.append(f'''<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>Roguelancer ASSET2 catalog</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<style>
:root{{--bg:#101318;--panel:#181d25;--ink:#e6e9ef;--mute:#9aa3b2;--line:#2a313d;--ok:#3fb37f;--warn:#d9a441;--bad:#d9544f;--accent:#5aa9e6}}
*{{box-sizing:border-box}}body{{margin:0;font:15px/1.5 system-ui,Segoe UI,sans-serif;background:var(--bg);color:var(--ink)}}
main{{max-width:1400px;margin:0 auto;padding:24px}}h1{{font-size:28px;margin:0 0 4px}}h2{{margin:40px 0 4px;border-bottom:1px solid var(--line);padding-bottom:6px}}
p.lead,p.sec{{color:var(--mute);max-width:900px}}nav a{{color:var(--accent);margin-right:14px;text-decoration:none}}
.stats{{display:flex;gap:12px;flex-wrap:wrap;margin:16px 0}}.stat{{background:var(--panel);border:1px solid var(--line);border-radius:8px;padding:10px 14px}}.stat b{{display:block;font-size:22px}}
.grid{{display:grid;grid-template-columns:repeat(auto-fill,minmax(420px,1fr));gap:14px}}
.card{{background:var(--panel);border:1px solid var(--line);border-radius:10px;padding:12px}}.card header{{display:flex;flex-wrap:wrap;gap:6px;align-items:baseline}}
.card h3{{margin:0;font-size:16px}}code{{color:var(--mute);font-size:12px}}.pill{{font-size:11px;border:1px solid var(--line);border-radius:999px;padding:1px 8px;color:var(--mute)}}
.pill.ok{{border-color:var(--ok);color:var(--ok)}}.pill.warn{{border-color:var(--warn);color:var(--warn)}}.pill.bad{{border-color:var(--bad);color:var(--bad)}}
.imgs{{display:flex;gap:6px;overflow-x:auto;margin:8px 0}}figure{{margin:0}}img{{height:150px;border-radius:6px;display:block;background:#000}}figcaption{{font-size:11px;color:var(--mute)}}
table{{width:100%;border-collapse:collapse;font-size:12px}}th{{text-align:left;color:var(--mute);font-weight:500;width:34%;vertical-align:top;padding:2px 6px 2px 0}}td{{padding:2px 0;word-break:break-word}}
.verdict{{margin:6px 0;font-size:13px}}\ntable.lic td,table.lic th{{border-bottom:1px solid var(--line);padding:4px 8px;width:auto}}a{{color:var(--accent)}}
</style></head><body><main>
<h1>Roguelancer ASSET2 asset catalog</h1>
<p class="lead">Curated from NEWASSETS ({inv['files']} files, {inv['bytes'] / 1e9:.2f} GB, {inv['unique_hashes']} unique hashes, {inv['duplicate_groups']} duplicate groups). Every picture below is a real render: Blender previews of the converted asset and, where present, screenshots from Roguelancer's own renderer (<code>--asset-showcase</code>). The GitHub repository is public, so only licence-verified assets are committed; everything else is built into a local evaluation content root.</p>
<div class="stats"><div class="stat"><b>{totals['converted']}</b>converted assets</div><div class="stat"><b>{totals['runtime_ok']}</b>loaded and rendered in game</div>
<div class="stat"><b>{len(sky_cards)}</b>skyboxes</div><div class="stat"><b>{totals['source_bytes'] / 1e6:.0f} MB → {totals['runtime_bytes'] / 1e6:.0f} MB</b>unique source → runtime package</div></div>
<nav>{''.join(f'<a href="#{k}">{esc(t)}</a>' for k, t, _ in SECTIONS)}<a href="#licensing">Licensing status</a><a href="#ships">Spacecraft comparison</a><a href="#skyboxes">Skyboxes</a></nav>''')
    for k, title, desc in SECTIONS:
        parts.append(f'<h2 id="{k}">{esc(title)} ({len(cards[k])})</h2><p class="sec">{esc(desc)}</p><div class="grid">')
        parts.extend(render_card(c) for c in sorted(cards[k], key=lambda c: c["id"]))
        parts.append("</div>")
    by_coll = {}
    for sid, spec in specs.items():
        if spec["category"] != "Calibration":
            by_coll.setdefault(collection_of(spec["source"]), []).append(sid)
    order = {"unsuitable": 0, "pending": 1, "attribution": 2, "verified": 3}
    rows = []
    for coll, lc in sorted(lic["collections"].items(), key=lambda kv: (order.get(kv[1]["class"], 1), kv[0])):
        ids = ", ".join(f'<a href="#{esc(i)}">{esc(i)}</a>' for i in sorted(by_coll.get(coll, [])))
        rows.append(f"<tr><td><code>{esc(coll)}</code></td><td>{esc(lc['class'])}</td><td>{esc(lc.get('evidence', ''))}"
                    f"{(' <em>' + esc(lc['conditions']) + '</em>') if lc.get('conditions') else ''}</td><td>{ids or '-'}</td></tr>")
    pending = sum(1 for lc in lic["collections"].values() if lc["class"] == "pending")
    parts.append(f'<h2 id="licensing">Licensing status</h2><p class="sec">{pending} source collections are <b>pending</b>: no licence file came with the download and no matching store page was found. Their assets stay in the local evaluation root and must not enter the public repository or a release until the owner confirms the licence. <b>Unsuitable</b> collections are franchise or brand designs and are not converted.</p>'
                 '<table class="lic"><tr><th>Collection</th><th>Class</th><th>Evidence / conditions</th><th>Assets</th></tr>' + "".join(rows) + "</table>")
    parts.append('<h2 id="ships">Spacecraft comparison</h2><p class="sec">Candidates grouped by narrative role. The owner makes the final assignment; a ship can appear in more than one group.</p>')
    for role, title in SHIP_GROUPS:
        parts.append(f"<h3>{esc(title)} ({len(ship_cards[role])})</h3><div class='grid'>")
        parts.extend(render_card(c) for c in ship_cards[role])
        parts.append("</div>")
    parts.append(f'<h2 id="skyboxes">Skyboxes ({len(sky_cards)})</h2><p class="sec">Equirectangular panoramas resampled to 4096x2048 for <code>SpaceSkybox</code>; in-game captures look at the wrap seam (-Z) and the pole.</p><div class="grid">')
    parts.extend(render_card(c) for c in sky_cards)
    parts.append("</div><p class='sec'>Generated by tools/asset_pipeline/build_catalog.py.</p></main></body></html>")
    open(os.path.join(cat_dir, "index.html"), "w", encoding="utf-8").write("\n".join(parts))
    print("catalog:", os.path.join(cat_dir, "index.html"), {k: len(v) for k, v in cards.items()}, totals)


if __name__ == "__main__":
    main()
