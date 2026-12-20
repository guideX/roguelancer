"""Procedural texture generator for the RogueLancer trade-lane ring.

Run with any Python 3 that has numpy + Pillow:
    python gen_textures.py
Writes into ../ (the game content folder):
    lane_ring_panels.png  - tileable 1024^2 hull albedo (RGB) + gloss (A)
    lane_streak.png       - 512x64 tileable energy streak strip for the corridor
    lane_glow.png         - 128^2 soft radial sprite (halos / motes)
All output is deterministic (fixed seeds) so the asset can be rebuilt exactly.
"""
import os
import numpy as np
from PIL import Image

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
rng = np.random.default_rng(20031)


def tile_noise(size, cells, seed):
    """Tileable value noise via periodic bilinear upsampling of a random grid."""
    r = np.random.default_rng(seed)
    grid = r.random((cells, cells))
    x = np.arange(size) * cells / size
    i0 = np.floor(x).astype(int) % cells
    i1 = (i0 + 1) % cells
    f = x - np.floor(x)
    f = f * f * (3 - 2 * f)
    a = grid[i0][:, i0] * (1 - f)[None, :] + grid[i0][:, i1] * f[None, :]
    b = grid[i1][:, i0] * (1 - f)[None, :] + grid[i1][:, i1] * f[None, :]
    return a * (1 - f)[:, None] + b * f[:, None]


def fbm(size, base, octaves, seed):
    out = np.zeros((size, size))
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        out += tile_noise(size, base * (2 ** o), seed + o) * amp
        tot += amp
        amp *= 0.5
    return out / tot


def panels():
    S = 1024
    yy, xx = np.mgrid[0:S, 0:S]
    base = np.full((S, S), 0.52)

    # Large plate layout: irregular subdivisions of a 4x4 grid (tileable).
    plate_tone = np.zeros((S, S))
    seam = np.zeros((S, S))
    rivet = np.zeros((S, S))
    cell = S // 4
    r = np.random.default_rng(7)
    rects = []
    for gy in range(4):
        for gx in range(4):
            x0, y0 = gx * cell, gy * cell
            split = r.integers(0, 3)
            if split == 0:
                rects.append((x0, y0, cell, cell))
            elif split == 1:
                h = cell // 2
                rects += [(x0, y0, cell, h), (x0, y0 + h, cell, cell - h)]
            else:
                w = cell // 2 if r.random() < 0.5 else cell // 3
                rects += [(x0, y0, w, cell), (x0 + w, y0, cell - w, cell // 2),
                          (x0 + w, y0 + cell // 2, cell - w, cell - cell // 2)]
    for (x0, y0, w, h) in rects:
        tone = r.normal(0.0, 0.028)
        plate_tone[y0:y0 + h, x0:x0 + w] = tone
        # seams: 3px dark groove with 1px bright lip
        seam[y0:y0 + h, x0:x0 + 3] = 1
        seam[y0:y0 + 3, x0:x0 + w] = 1
        seam[y0:y0 + h, x0 + 3:x0 + 4] = -0.6
        seam[y0 + 3:y0 + 4, x0:x0 + w] = -0.6
        # rivet rows along the long edges
        if w >= h:
            for px in range(x0 + 12, x0 + w - 8, 24):
                for py in (y0 + 10, y0 + h - 10):
                    d = (xx[py - 3:py + 4, px - 3:px + 4] - px) ** 2 + (yy[py - 3:py + 4, px - 3:px + 4] - py) ** 2
                    rivet[py - 3:py + 4, px - 3:px + 4] = np.maximum(rivet[py - 3:py + 4, px - 3:px + 4], (d <= 6) * 1.0)
        else:
            for py in range(y0 + 12, y0 + h - 8, 24):
                for px in (x0 + 10, x0 + w - 10):
                    d = (xx[py - 3:py + 4, px - 3:px + 4] - px) ** 2 + (yy[py - 3:py + 4, px - 3:px + 4] - py) ** 2
                    rivet[py - 3:py + 4, px - 3:px + 4] = np.maximum(rivet[py - 3:py + 4, px - 3:px + 4], (d <= 6) * 1.0)
        # occasional inset service hatch
        if r.random() < 0.35 and w > 80 and h > 80:
            hx, hy = x0 + w // 2 - 24, y0 + h // 2 - 16
            seam[hy:hy + 32, hx:hx + 2] = 1
            seam[hy:hy + 32, hx + 46:hx + 48] = 1
            seam[hy:hy + 2, hx:hx + 48] = 1
            seam[hy + 30:hy + 32, hx:hx + 48] = 1
            plate_tone[hy + 2:hy + 30, hx + 2:hx + 46] -= 0.03

    grime = fbm(S, 4, 5, 11)
    streaks = fbm(S, 8, 3, 23)
    # vertical-ish wear streaks: stretch noise along y
    streak_v = np.repeat(tile_noise(S, 64, 31)[::16, :], 16, axis=0)
    chips = (fbm(S, 32, 2, 41) > 0.80).astype(float)

    lum = base + plate_tone
    lum -= 0.07 * (grime - 0.5)
    lum -= 0.06 * np.clip(streak_v - 0.55, 0, 1) * 3 * streaks
    lum = np.where(seam > 0, lum * 0.45, lum)
    lum = np.where(seam < 0, lum + 0.06, lum)
    lum += rivet * 0.12
    lum += chips * 0.035
    lum = np.clip(lum, 0, 1)

    # Cool blue-grey industrial metal with slight warm grime.
    rgb = np.stack([lum * 0.93 + grime * 0.03, lum * 0.96 + grime * 0.02, lum * 1.02], -1)
    gloss = np.clip(0.55 + plate_tone * 2 - (grime - 0.5) * 0.5 - (seam > 0) * 0.4 + chips * 0.25, 0, 1)
    img = np.dstack([np.clip(rgb, 0, 1), gloss])
    Image.fromarray((img * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "lane_ring_panels.png"))


def streak():
    W, H = 512, 64
    x = np.arange(W) / W
    y = (np.arange(H) + 0.5) / H
    img = np.zeros((H, W))
    r = np.random.default_rng(99)
    for _ in range(46):
        cy = r.random()
        cx = r.random()
        length = r.uniform(0.08, 0.45)
        width = r.uniform(0.004, 0.02)
        bright = r.uniform(0.25, 1.0)
        dx = (x - cx) % 1.0  # wrap -> tileable in U
        tail = np.clip(1 - dx / length, 0, 1) ** 1.6
        head = np.exp(-((dx - 0.0) ** 2) / 0.00002)
        prof = np.exp(-((y - cy) ** 2) / (2 * width ** 2))
        img += np.outer(prof, (tail + head * 0.5) * bright)
    # soft edge falloff across V so the ribbon has no hard border
    edge = np.sin(np.pi * y) ** 1.5
    img = np.clip(img * edge[:, None], 0, 1)
    Image.fromarray((img * 255).astype(np.uint8), "L").convert("RGB").save(os.path.join(OUT, "lane_streak.png"))


def glow():
    S = 128
    yy, xx = np.mgrid[0:S, 0:S]
    d = np.sqrt((xx - S / 2 + 0.5) ** 2 + (yy - S / 2 + 0.5) ** 2) / (S / 2)
    g = np.clip(1 - d, 0, 1) ** 2.2 * 0.75 + np.exp(-(d ** 2) / 0.01) * 0.25
    g = np.clip(g, 0, 1)
    Image.fromarray((g * 255).astype(np.uint8), "L").convert("RGB").save(os.path.join(OUT, "lane_glow.png"))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    panels()
    streak()
    glow()
    print("textures written to", OUT)
