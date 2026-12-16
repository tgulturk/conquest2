"""Cuts the sprite sheets in public/assets/sprites into one transparent WebP per object.

The sheets have a flat magenta (#FF00FF) background. It is keyed out with a soft edge, the magenta
fringe is removed from the foliage, and each separate object becomes its own file in cut/.
Run: python scripts/cut-sprites.py
"""
import json
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

SRC = Path(__file__).resolve().parent.parent / "public" / "assets" / "sprites"
OUT = SRC / "cut"
OUT.mkdir(exist_ok=True)

# Row by row names, left to right.
NAMES = {
    "trees": [f"oak{i}" for i in range(1, 7)] + [f"pine{i}" for i in range(1, 7)],
    "bushes": [f"bush{i}" for i in range(1, 5)] + [f"grass{i}" for i in range(1, 7)] + [f"fern{i}" for i in range(1, 3)],
    "rocks": [f"boulder{i}" for i in range(1, 5)] + [f"stones{i}" for i in range(1, 5)] + [f"cliff{i}" for i in range(1, 5)],
}

manifest = {}
for sheet, names in NAMES.items():
    path = next(SRC.glob(sheet + ".*"))
    rgb = np.asarray(Image.open(path).convert("RGB")).astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]

    magenta = np.minimum(r, b) - g            # large for the background, negative for leaves and stone
    alpha = 1.0 - np.clip((magenta - 40.0) / 90.0, 0.0, 1.0)

    # Take the pink out of the edge pixels. Plants get all of it, because green foliage has no pink in it;
    # stone is allowed its warm browns.
    strength = 1.0 if sheet != "rocks" else 0.9
    spill = np.clip(magenta + (8.0 if sheet != "rocks" else 0.0), 0.0, None) * strength
    rgb[..., 0] = np.clip(r - spill, 0, 255)
    rgb[..., 2] = np.clip(b - spill, 0, 255)

    if sheet != "rocks":
        # What is left is reddish-pink fringe: foliage never has more red than green.
        rgb[..., 0] = np.minimum(rgb[..., 0], rgb[..., 1] * 1.04 + 4)
        rgb[..., 2] = np.minimum(rgb[..., 2], rgb[..., 1] * 1.02 + 2)

    solid = alpha > 0.5
    solid = ndimage.binary_opening(solid, iterations=2)
    # Join the stray pebbles and twigs of one object into one blob so it stays a single sprite.
    blobs, count = ndimage.label(ndimage.binary_dilation(solid, iterations=14))
    boxes = []
    for i, sl in enumerate(ndimage.find_objects(blobs), start=1):
        if (blobs[sl] == i).sum() < 0.002 * solid.size:
            continue
        boxes.append(sl)
    boxes.sort(key=lambda s: (round((s[0].start + s[0].stop) / 2 / (solid.shape[0] / 3.5)), s[1].start))
    if len(boxes) != len(names):
        print(f"{sheet}: found {len(boxes)} objects, expected {len(names)}")

    rgba = np.dstack([rgb, alpha * 255]).astype(np.uint8)
    manifest[sheet] = []
    for name, sl in zip(names, boxes):
        pad = 6
        y0, y1 = max(0, sl[0].start - pad), min(solid.shape[0], sl[0].stop + pad)
        x0, x1 = max(0, sl[1].start - pad), min(solid.shape[1], sl[1].stop + pad)
        crop = rgba[y0:y1, x0:x1].copy()
        Image.fromarray(crop).save(OUT / f"{name}.webp", quality=90, method=6)
        manifest[sheet].append({"name": name, "w": int(x1 - x0), "h": int(y1 - y0)})
    print(sheet, len(manifest[sheet]), "sprites")

(OUT / "manifest.json").write_text(json.dumps(manifest, indent=1))
