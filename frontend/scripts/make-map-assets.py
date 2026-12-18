"""Prepares the map pictures for the browser.

- public/map/world.webp: the 4096 px map (four 2048 px pictures from docs/art side by side), recompressed.
- public/map/village_t1..t4.webp: the village pictures with the meadow around them faded to transparent,
  so they sit on the map's own ground. Run: python scripts/make-map-assets.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "public/map"
OUT.mkdir(exist_ok=True)

Image.open(ROOT / "public/assets/map.webp").convert("RGB").save(OUT / "world.webp", quality=82, method=6)

SIZE = 512
yy, xx = np.mgrid[0:SIZE, 0:SIZE]
dist = np.hypot(xx - SIZE / 2, yy - SIZE / 2) / (SIZE / 2)
# Opaque up to 62% of the radius, fading to nothing at 96%.
alpha = np.clip((0.96 - dist) / (0.96 - 0.62), 0, 1)
alpha = alpha * alpha * (3 - 2 * alpha)

for tier in range(1, 5):
    src = Image.open(ROOT / f"public/assets/tiles/village_tile{tier}.webp").convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    rgba = np.dstack([np.asarray(src), (alpha * 255).astype(np.uint8)])
    Image.fromarray(rgba).save(OUT / f"village_t{tier}.webp", quality=90, method=6)

for f in sorted(OUT.iterdir()):
    print(f.name, round(f.stat().st_size / 1024), "KB")
