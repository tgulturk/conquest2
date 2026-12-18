"""Removes the dark hedge ring that circles each village clearing in public/assets/map.webp.

The ring is a thin dark line (about 8 px) at a radius of 56-104 px from the slot centre. A black top-hat finds thin
dark structures; only those inside the ring zone and darker than DARK are filled in from the nearest untouched pixel.
Run after find-slots.py (it needs src/mapSlots.json), then make-map-assets.py. Run once per fresh map picture.
Usage: python scripts/remove-rings.py [preview.png]   (with a path it only writes a before/after preview)
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
MAP = ROOT / "public/assets/map.webp"
R_MIN, R_MAX = 56, 104
DARK = 62  # luminance below which a thin structure counts as hedge
DEPTH = 22  # how much darker than its surroundings the line must be
THIN = 13  # disc size of the top-hat: lines thinner than this are caught

img = Image.open(MAP).convert("RGB")
a = np.asarray(img).astype(np.float32)
lum = a.mean(-1)
slots = json.loads((ROOT / "src/mapSlots.json").read_text())["slots"]

# Thin dark things: closing (fills thin dark lines) minus the original.
r = THIN // 2
yy, xx = np.ogrid[-r:r + 1, -r:r + 1]
disc = (xx * xx + yy * yy) <= r * r
tophat = ndimage.grey_closing(lum, footprint=disc) - lum
thin = (tophat > DEPTH) & (lum < DARK)

zone = np.zeros(lum.shape, bool)
H, W = lum.shape
for s in slots:
    x0, x1 = max(0, s["px"] - R_MAX), min(W, s["px"] + R_MAX + 1)
    y0, y1 = max(0, s["py"] - R_MAX), min(H, s["py"] + R_MAX + 1)
    gy, gx = np.mgrid[y0:y1, x0:x1]
    d = np.hypot(gx - s["px"], gy - s["py"])
    zone[y0:y1, x0:x1] |= (d >= R_MIN) & (d <= R_MAX)

mask = ndimage.binary_dilation(thin & zone, iterations=2)
print("pixels to fill:", int(mask.sum()))

# Fill from the nearest clean pixel, then smooth only the filled pixels.
idx = ndimage.distance_transform_edt(mask, return_distances=False, return_indices=True)
filled = a[idx[0], idx[1]]
smooth = np.stack([ndimage.gaussian_filter(filled[..., c], 1.0) for c in range(3)], -1)
out = np.where(mask[..., None], smooth, a)

if len(sys.argv) > 1:
    pairs = []
    for s in (slots[5], slots[20], slots[40]):
        box = (s["px"] - 130, s["py"] - 130, s["px"] + 130, s["py"] + 130)
        pairs.append(np.hstack([np.asarray(img.crop(box)), np.asarray(Image.fromarray(out.astype(np.uint8)).crop(box))]))
    Image.fromarray(np.vstack(pairs)).save(sys.argv[1])
else:
    Image.fromarray(out.astype(np.uint8)).save(MAP, "WEBP", quality=85, method=6)
    print("saved", MAP)
